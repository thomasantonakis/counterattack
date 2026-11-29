using System;
using System.Collections.Generic;
using System.Reflection;
using CounterAttack.Online;
using NUnit.Framework;
using UnityEngine;

[Category("OnlineAwaySetup")]
public sealed class OnlineAwaySetupEditorTests
{
    private const BindingFlags InstanceMembers = BindingFlags.Instance | BindingFlags.NonPublic;

    [TestCase(false)]
    [TestCase(true)]
    public void AwayJoinsWithLastValidDefaultsAndOwnsLaterEdits(bool invalidAtJoin)
    {
        var owner = new GameObject("Online Away setup test");
        owner.SetActive(false);
        try
        {
            var session = owner.AddComponent<OnlineFrontendSession>();
            var initial = OnlineSetupAgreementEditorTests.Valid();
            var pending = OnlineSetupRules.Copy(initial);
            var sessionType = typeof(OnlineFrontendSession);
            sessionType.GetField("initial", InstanceMembers).SetValue(session, initial);
            sessionType.GetProperty("CaptureEarlySetup", InstanceMembers)
                .SetValue(session, (Func<GameSettings>)(() => pending));

            if (invalidAtJoin)
            {
                pending.awayTeamName = "Earlier Away";
                sessionType.GetMethod("SampleEarlySetup", InstanceMembers).Invoke(session, null);
                pending.awayTeamName = pending.homeTeamName;
            }
            else
            {
                pending.awayTeamName = "Latest Away";
            }

            var compatibility = new OnlineCompatibility("setup-protocol", "setup-rules", "setup-catalog");
            var protocol = new OnlineMatchProtocol("away-setup", "host", "guest", "host", compatibility);
            Assert.That(protocol.BindAuthenticatedAccount("host", "frontend-host", compatibility), Is.True);
            var host = (OnlineSetupHostChannel)sessionType.GetMethod("CreateHostSetupChannel", InstanceMembers)
                .Invoke(session, new object[] { protocol, "guest", (Func<double>)(() => 0) });
            var guest = new OnlineSetupGuestChannel(protocol.MatchId, "host", compatibility, OnlineTeam.Home, () => 0);
            var packets = new Queue<(OnlineSessionChannel receiver, string sender, byte[] packet)>();
            host.Outgoing += packet => packets.Enqueue((guest, "host", packet));
            guest.Outgoing += packet => packets.Enqueue((host, "guest", packet));
            void Deliver()
            {
                for (int i = 0; packets.Count > 0 && i < 64; i++)
                {
                    var message = packets.Dequeue();
                    Assert.That(message.receiver.Receive(message.sender, message.packet, message.packet.Length), Is.True);
                }
                Assert.That(packets, Is.Empty);
            }

            pending.awayTeamName = "Host edit after claim";
            host.Begin();
            Deliver();

            Assert.That(host.Ready && guest.Ready, Is.True);
            Assert.That(guest.Client.Team, Is.EqualTo(OnlineTeam.Away));
            Assert.That(guest.Client.ViewSettings().awayTeamName, Is.EqualTo(invalidAtJoin ? "Earlier Away" : "Latest Away"));
            Assert.That(guest.Client.ViewSettings().awayKit, Is.EqualTo(pending.awayKit));
            Assert.That(guest.Client.ViewSettings().awayGKKit, Is.EqualTo(pending.awayGKKit));
            Assert.That(guest.Client.LocalReady, Is.False);

            host.Client.Edit(pending);
            Deliver();
            Assert.That(guest.Client.ViewSettings().awayTeamName, Is.EqualTo(invalidAtJoin ? "Earlier Away" : "Latest Away"));

            var away = guest.Client.ViewSettings();
            away.awayTeamName = "Guest's club";
            Assert.That(guest.Client.Confirm(away), Is.True);
            Deliver();
            Assert.That(host.Client.ViewSettings().awayTeamName, Is.EqualTo("Guest's club"));
            Assert.That(guest.Client.LocalReady, Is.True);
            Assert.That(host.Ready && guest.Ready, Is.True);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(owner);
        }
    }
}
