using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CounterAttack.Online;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class OnlineHandPointerEditorTests
{
    private const BindingFlags Internal = BindingFlags.Instance | BindingFlags.NonPublic;
    private const string MatchId = "online-hand-pointers";
    private const string OverlayPath = "Assets/Resources/UI/HUD/OnlineTeamPointers.prefab";

    [Test]
    public void RoomWireCarriesAHandWithoutAPitchProjection()
    {
        var pointer = OnlineRoomPointers.Project(null, default, new Vector2(300, 450));
        Assert.That(pointer.visible, Is.False);
        Assert.That(CaptureScreen(pointer, new Vector2(300, 450), new Vector2(1200, 600)), Is.True);

        var wire = new OnlineGroundPassWire();
        var packet = OnlineGroundPassWire.Encode(new OnlineGroundPassMessage
        {
            kind = "pointer", matchId = MatchId, sequence = 1, connectionGeneration = 1,
            peerNonce = Guid.NewGuid().ToString("N"), pointer = pointer
        }).Single();

        var received = wire.Receive(packet, packet.Length).pointer;
        var screen = typeof(OnlineRoomPointer).GetMethod("ScreenPoint", Internal)
            .Invoke(received, new object[] { new Vector2(1920, 1080) });
        Assert.That(screen, Is.EqualTo(new Vector2(480, 810)));
        Assert.That(received.hoveredToken, Is.Null);
        Assert.That(received.targetRevision, Is.Null);
    }

    [TestCase(-1f, 10f)]
    [TestCase(10f, 600f)]
    [TestCase(float.NaN, 10f)]
    public void PointerOutsideTheWindowHasNoScreenPosition(float x, float y)
    {
        var pointer = new OnlineRoomPointer();
        Assert.That(CaptureScreen(pointer, new Vector2(x, y), new Vector2(1200, 600)), Is.False);
        Assert.That(pointer.screenX, Is.Null);
        Assert.That(pointer.screenY, Is.Null);
    }

    [TestCase("setup", "draft")]
    [TestCase("draft", "setup")]
    public void FrontendHandsUseTheAuthenticatedPeerAndExpireInTheirOwnScene(string stage, string otherStage)
    {
        var (host, guest, flush, advance) = Connect();
        Publish(guest, stage, new OnlineRoomPointer { screenX = 0.25f, screenY = 0.75f, icon = 1 });
        flush();
        Assert.That(Read(host, stage)?.screenX, Is.EqualTo(0.25f));
        Assert.That(Read(host, otherStage), Is.Null);

        var stale = new OnlineSessionMessage
        {
            kind = "pointer", status = stage, matchId = MatchId, nonce = host.Nonce, sequence = 1,
            pointer = new OnlineRoomPointer { screenX = 0.8f, screenY = 0.8f }
        };
        var packet = OnlineSessionWire.Encode(stale).Single();
        Assert.That(host.Receive("stranger", packet, packet.Length), Is.False);
        Assert.That(host.Receive("away", packet, packet.Length), Is.False);
        Assert.That(Read(host, stage)?.screenX, Is.EqualTo(0.25f));

        Publish(host, stage, new OnlineRoomPointer { screenX = 0.5f, screenY = 0.1f });
        flush();
        Assert.That(Read(guest, stage)?.screenX, Is.EqualTo(0.5f));
        advance(0.61);
        Assert.That(Read(host, stage), Is.Null);
        Assert.That(Read(guest, stage), Is.Null);
    }

    [Test]
    public void SetupPointerKitFollowsTheSelectedOutfieldKitBeforeAndAfterTheReply()
    {
        var (host, guest, flush, _) = Connect();
        var proposed = guest.Client.ViewSettings();
        var original = proposed.awayKit;
        Assert.That(Kits(guest.Client), Is.EqualTo((proposed.homeKit, original)));
        proposed.awayKit = TokenKitCatalog.GetAllPresets().Select(kit => kit.Id).First(id =>
        {
            if (id == original || id.StartsWith("gk", StringComparison.Ordinal)) return false;
            var candidate = OnlineSetupRules.Copy(proposed);
            candidate.awayKit = id;
            return string.IsNullOrEmpty(OnlineSetupRules.Validate(candidate));
        });
        guest.Client.Edit(proposed);
        Assert.That(Kits(guest.Client), Is.EqualTo((proposed.homeKit, proposed.awayKit)));
        Assert.That(Kits(host.Client).away, Is.EqualTo(original));
        flush();
        Assert.That(Kits(host.Client), Is.EqualTo((proposed.homeKit, proposed.awayKit)));
        Assert.That(Kits(guest.Client), Is.EqualTo((proposed.homeKit, proposed.awayKit)));
    }

    [Test]
    public void SpectatorPublicationContainsBothHandsAndOnlyTheirGeometry()
    {
        var settings = OnlineSetupAgreementEditorTests.Valid();
        var home = new OnlineRoomPointer { screenX = 0.25f, screenY = 0.5f, hoveredToken = "home-1" };
        var away = new OnlineRoomPointer { screenX = 0.75f, screenY = 0.5f, targetX = 1, targetZ = 2, targetRevision = 3 };
        Assert.That(OnlineSpectatorPregameWire.TryEncode(MatchId, 1, settings,
            new OnlineSetupState { settings = settings }, null, out var payload, home, away), Is.True);
        var stream = new OnlineSpectatorStream(MatchId);
        foreach (var packet in stream.Encode(payload)) stream.Receive(packet, packet.Length);
        JObject snapshot = stream.Latest;
        Assert.That((float)snapshot["homePointer"]["screenX"], Is.EqualTo(0.25f));
        Assert.That((float)snapshot["awayPointer"]["screenX"], Is.EqualTo(0.75f));
        Assert.That(snapshot["homePointer"]["hoveredToken"], Is.Null);
        Assert.That(snapshot["awayPointer"]["targetRevision"], Is.Null);
    }

    [Test]
    public void AuthoredOverlayRendersAboveOpenDropdownsWithoutInterceptingInput()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(OverlayPath);
        var overlay = prefab.GetComponent<OnlineRoomPointers>();
        var spectatorAway = new SerializedObject(overlay).FindProperty("spectatorAwayIcon").objectReferenceValue;
        Assert.That(spectatorAway, Is.Not.Null);
        // Unity's Dropdown and TMP_Dropdown create popup canvases at order 30000.
        Assert.That(prefab.GetComponent<Canvas>().sortingOrder, Is.GreaterThan(30000));
        Assert.That(prefab.GetComponentsInChildren<UnityEngine.UI.Graphic>(true).All(graphic => !graphic.raycastTarget), Is.True);
        Assert.That(overlay.hoverIcon, Is.Not.Null);
    }

    [Test]
    public void AuthoredOverlayShowsTheHandWithoutACameraAndClearsItOnExit()
    {
        var root = PrefabUtility.LoadPrefabContents(OverlayPath);
        try
        {
            var overlay = root.GetComponent<OnlineRoomPointers>();
            typeof(OnlineRoomPointers).GetMethod("Awake", Internal).Invoke(overlay, null);
            var draw = typeof(OnlineRoomPointers).GetMethod("Draw", Internal);
            var pointer = new OnlineRoomPointer { screenX = 0.2f, screenY = 0.8f };
            draw.Invoke(overlay, new object[] { overlay.remoteMarker, overlay.remoteIcon, pointer, null, false });
            Assert.That(overlay.remoteMarker.gameObject.activeSelf, Is.True);
            Assert.That(overlay.remoteIcon.texture, Is.SameAs(overlay.hoverIcon));
            Assert.That(overlay.remoteIcon.color, Is.EqualTo(Color.white));

            draw.Invoke(overlay, new object[] { overlay.remoteMarker, overlay.remoteIcon, new OnlineRoomPointer(), null, false });
            Assert.That(overlay.remoteMarker.gameObject.activeSelf, Is.False);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static bool CaptureScreen(OnlineRoomPointer pointer, Vector2 screen, Vector2 size) =>
        (bool)typeof(OnlineRoomPointer).GetMethod("CaptureScreen", Internal).Invoke(pointer, new object[] { screen, size });

    private static OnlineRoomPointer Read(OnlineSessionChannel receiver, string stage) =>
        (OnlineRoomPointer)typeof(OnlineSessionChannel).GetMethod("ReadPeerPointer", Internal).Invoke(receiver, new object[] { stage });

    private static void Publish(OnlineSessionChannel sender, string stage, OnlineRoomPointer pointer) =>
        typeof(OnlineSessionChannel).GetMethod("PublishPointer", Internal).Invoke(sender, new object[] { stage, pointer });

    private static (string home, string away) Kits(OnlineSetupClient client) =>
        ((string, string))typeof(OnlineSetupClient).GetProperty("PointerKits", Internal).GetValue(client);

    private static (OnlineSetupHostChannel host, OnlineSetupGuestChannel guest, Action flush, Action<double> advance) Connect()
    {
        double now = 0;
        var compatibility = new OnlineCompatibility("test-protocol", "test-rules", "test-catalog");
        var protocol = new OnlineMatchProtocol(MatchId, "home", "away", "home", compatibility);
        protocol.BindAuthenticatedAccount("home", "host-connection", compatibility);
        var host = new OnlineSetupHostChannel(protocol, "host-connection", "away", OnlineSetupAgreementEditorTests.Valid(), () => now);
        var guest = new OnlineSetupGuestChannel(MatchId, "home", compatibility, OnlineTeam.Home, () => now);
        var pending = new Queue<(OnlineSessionChannel receiver, string sender, byte[] packet)>();
        host.Outgoing += packet => pending.Enqueue((guest, "home", packet));
        guest.Outgoing += packet => pending.Enqueue((host, "away", packet));
        void Flush()
        {
            while (pending.TryDequeue(out var item))
                Assert.That(item.receiver.Receive(item.sender, item.packet, item.packet.Length), Is.True);
        }
        host.Begin();
        Flush();
        return (host, guest, Flush, seconds => now += seconds);
    }
}
