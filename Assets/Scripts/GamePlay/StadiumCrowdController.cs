using System;
using System.Collections;
using System.Collections.Generic;
using CounterAttack.Online;
using UnityEngine;
using UnityEngine.Rendering;

[Serializable]
public sealed class StadiumCrowdSection
{
    public int section;
    public bool upperTier;
    public Renderer seats;
    public Renderer spectators;
    public Color32[] neutralTops;
    public Color32[] neutralTrousers;
}

public enum StadiumCrowdReaction { Ambient, Leading, Cheer, Disappointment, Angry }

/// <summary>Applies match colours and reactions to authored crowd geometry.</summary>
public sealed class StadiumCrowdController : MonoBehaviour
{
    [SerializeField] private StadiumCrowdSection[] sections = Array.Empty<StadiumCrowdSection>();
    [Tooltip("Reference block (zero-based), counted as position 1. Away fans occupy the following blocks counterclockwise in BOTH tiers.")]
    [SerializeField, Range(8, 13)] private int clubAwaySection = 10;
    [Tooltip("Number of consecutive blocks counterclockwise from the reference, in each tier. 3 means positions 2–4, six sections total.")]
    [SerializeField, Range(1, 6)] private int clubAwaySectionCount = 3;
    private readonly List<Texture2D> outfitTextures = new();
    private bool applied;
    private readonly List<Renderer> animatedSections = new();
    private MaterialPropertyBlock reactionProperties;
    private Vector4 homeReaction, awayReaction, neutralReaction;
    public const float FoulReactionSeconds = 2.4f;
    private const float DisappointmentSeconds = 3.6f;
    private float foulStarted = float.NegativeInfinity;
    private float homeMissedShotAt = float.NegativeInfinity;
    private float awayMissedShotAt = float.NegativeInfinity;
    private long seenOnlineFoulSequence;
    private int seenHomeMissedShot, seenAwayMissedShot;

    public static readonly int ReactionId = Shader.PropertyToID("_CrowdReaction");
    public static readonly int AwayReactionId = Shader.PropertyToID("_CrowdAwayReaction");
    public static readonly int NeutralReactionId = Shader.PropertyToID("_CrowdNeutralReaction");
    private static readonly int EnabledId = Shader.PropertyToID("_PaletteEnabled");
    private static readonly int SeatId = Shader.PropertyToID("_SeatColor");
    private static readonly int TextureId = Shader.PropertyToID("_OutfitTex");
    // The north halfway aisle separates lower sections 03 and 04.
    public const int AmbientPrototypeSection = 3;
    public static readonly int AmbientId = Shader.PropertyToID("_CrowdAmbient");
    private static readonly int WidthId = Shader.PropertyToID("_OutfitWidth");

    public IReadOnlyList<StadiumCrowdSection> Sections => sections;
    public int AppliedSeed { get; private set; }
    public bool HasAppliedColours => applied;

    public void Configure(StadiumCrowdSection[] authoredSections) => sections = authoredSections;

    public bool IsClubAwaySection(int sectionIndex)
    {
        // Authored sections increase clockwise around the pitch. Exclude the
        // reference itself (position 1); select positions 2 through count + 1.
        int counterclockwiseDistance = (clubAwaySection - sectionIndex + 32) % 32;
        return counterclockwiseDistance >= 1 && counterclockwiseDistance <= clubAwaySectionCount;
    }

    [ContextMenu("Preview Colours/Fiorentina vs Real Madrid")]
    public void PreviewFiorentina()
    {
        if (Application.isPlaying) return;
        ApplyMatchColours(new MatchManager.GameSettings {
            matchType = "Regular", homeTeamName = "Fiorentina", awayTeamName = "Real Madrid",
            homeKit = "042", awayKit = "029"
        }, 271828);
    }

    [ContextMenu("Preview Colours/Germany vs Netherlands")]
    public void PreviewGermany()
    {
        if (Application.isPlaying) return;
        ApplyMatchColours(new MatchManager.GameSettings {
            matchType = "International", homeTeamName = "Germany", awayTeamName = "Netherlands",
            homeKit = "geraway", awayKit = "nedaway2"
        }, 271828);
    }

    [ContextMenu("Preview Colours/Clear Edit Mode Preview")]
    private void ClearPreview() { if (!Application.isPlaying) ClearColours(); }

    private IEnumerator Start()
    {
        // MatchManager loads the selected save in Start. Wait beyond all initial Starts.
        yield return null;
        while (MatchManager.Instance?.gameData?.gameSettings == null
            || string.IsNullOrWhiteSpace(MatchManager.Instance.gameData.gameSettings.homeKit)
            || string.IsNullOrWhiteSpace(MatchManager.Instance.gameData.gameSettings.awayKit))
            yield return null;
        ApplyMatchColours(MatchManager.Instance.gameData.gameSettings, Guid.NewGuid().GetHashCode());
    }

    public void ApplyMatchColours(MatchManager.GameSettings settings, int seed)
    {
        if (settings == null || (Application.isPlaying && applied)) return;
        ClearColours();
        AppliedSeed = seed;
        bool international = string.Equals(settings.matchType, "International", StringComparison.OrdinalIgnoreCase);
        var home = international ? NationalKit(settings.homeTeamName, false) : ClubKit(settings.homeKit);
        var away = international ? NationalKit(settings.awayTeamName, false) : ClubKit(settings.awayKit);
        var homeAlternate = international ? NationalKit(settings.homeTeamName, true) : Swap(home);
        var awayAlternate = international ? NationalKit(settings.awayTeamName, true) : Swap(away);
        var random = new System.Random(seed);
        Color seatColour = international ? RandomSeatColour(random) : home.Primary;

        foreach (var section in sections)
        {
            if (section.seats == null || section.spectators == null || section.neutralTops == null
                || section.neutralTrousers == null || section.neutralTops.Length != section.neutralTrousers.Length)
                throw new InvalidOperationException("Stadium section is missing its authored renderer or clothing metadata. Rebuild the stadium.");

            bool west = section.section >= 23 && section.section <= 30;
            bool east = section.section >= 7 && section.section <= 14;
            TokenKitInstructionPalette[] palettes;
            int[] percentages;
            // A null/neutral palette is represented by the last category, keeping
            // the original varied clothes, skin, hair and shoes intact.
            if (international && west)
            {
                palettes = new[] {home, homeAlternate}; percentages = new[] {80, 15, 5};
            }
            else if (international && east)
            {
                palettes = new[] {away, awayAlternate}; percentages = new[] {80, 15, 5};
            }
            else if (international)
            {
                palettes = new[] {home, homeAlternate, away, awayAlternate};
                percentages = new[] {30, 18, 20, 12, 20};
            }
            else if (west)
            {
                palettes = new[] {home, homeAlternate}; percentages = new[] {95, 5, 0};
            }
            else if (IsClubAwaySection(section.section))
            {
                palettes = new[] {away, awayAlternate}; percentages = new[] {80, 15, 5};
            }
            else
            {
                palettes = new[] {home, homeAlternate}; percentages = new[] {50, 30, 20};
            }

            int count = section.neutralTops.Length;
            int[] categories = AllocateAndShuffle(count, percentages, random);
            int width = Mathf.NextPowerOfTwo(Mathf.Max(1, count));
            var texture = new Texture2D(width, 2, TextureFormat.RGBA32, false, true)
            {
                name = $"Stadium Outfits {(section.upperTier ? "Upper" : "Lower")} {section.section + 1}",
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            bool mixed = international && !east && !west;
            bool awaySection = international ? east : !west && IsClubAwaySection(section.section);
            var pixels = new Color32[width * 2];
            for (int i = 0; i < count; i++)
            {
                int category = categories[i];
                bool neutral = category == palettes.Length;
                Color32 top = neutral ? section.neutralTops[i] : (Color32)palettes[category].Primary;
                Color32 trousers = neutral ? section.neutralTrousers[i] : (Color32)palettes[category].Secondary;
                // The atlas alpha identifies supporters independently of clothing colour.
                byte side = neutral ? (byte)0 : awaySection || (mixed && category >= 2) ? (byte)128 : (byte)255;
                top.a = trousers.a = side;
                pixels[i] = top;
                pixels[width + i] = trousers;
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            outfitTextures.Add(texture);
            var block = new MaterialPropertyBlock();
            block.SetFloat(EnabledId, 1);
            block.SetColor(SeatId, seatColour);
            block.SetTexture(TextureId, texture);
            block.SetFloat(WidthId, width);
            section.seats.SetPropertyBlock(block);
            if (Application.isPlaying && SupportsCrowdAnimation(section))
            {
                uint phase = (uint)seed + (uint)(section.section + (section.upperTier ? 32 : 0)) * 131u;
                block.SetVector(AmbientId, new Vector4(1f, phase % 149u, 1f, 1f));
                animatedSections.Add(section.spectators);
                reactionProperties ??= new MaterialPropertyBlock();
            }
            section.spectators.SetPropertyBlock(block);
        }
        applied = true;
    }

    private void OnEnable()
    {
        MatchEventAnnouncements.Published += OnMatchAnnouncement;
        GameplayAudioEvents.IncidentConfirmed += OnIncidentConfirmed;
    }

    private void OnDisable()
    {
        MatchEventAnnouncements.Published -= OnMatchAnnouncement;
        GameplayAudioEvents.IncidentConfirmed -= OnIncidentConfirmed;
        foulStarted = homeMissedShotAt = awayMissedShotAt = float.NegativeInfinity;
    }

    private void OnMatchAnnouncement(MatchBannerEvent kind, string detail)
    {
        if (kind == MatchBannerEvent.Foul && animatedSections.Count != 0 && !OnlineRoomSession.IsGuest)
            foulStarted = Time.timeSinceLevelLoad;
    }

    private void OnIncidentConfirmed(GameplayAudioEvents.IncidentCue cue)
    {
        if (animatedSections.Count == 0 || OnlineRoomSession.IsGuest || cue.Source != MatchManager.Instance) return;
        bool? shooterHome = ShooterForMissedShot(cue.Kind, cue.HomeTeam);
        if (shooterHome == true) homeMissedShotAt = Time.timeSinceLevelLoad;
        if (shooterHome == false) awayMissedShotAt = Time.timeSinceLevelLoad;
    }

    public static bool? ShooterForMissedShot(GameplayAudioEvents.IncidentKind kind, bool incidentTeamHome) => kind switch
    {
        GameplayAudioEvents.IncidentKind.OffTarget => incidentTeamHome,
        GameplayAudioEvents.IncidentKind.Save => !incidentTeamHome,
        _ => null
    };

    private void LateUpdate()
    {
        if (animatedSections.Count == 0) return;
        MatchManager match = MatchManager.Instance;
        var stats = match?.gameData?.stats;
        if (stats == null) return;

        float now = Time.timeSinceLevelLoad;
        bool guest = OnlineRoomSession.IsGuest;
        if (guest)
        {
            long foul = match.OnlineReplicaFoulSequence;
            if (foul != seenOnlineFoulSequence && foul > 0) foulStarted = now;
            seenOnlineFoulSequence = foul;
            if (match.OnlineReplicaHomeMissedShotRevision > seenHomeMissedShot) homeMissedShotAt = now;
            if (match.OnlineReplicaAwayMissedShotRevision > seenAwayMissedShot) awayMissedShotAt = now;
            seenHomeMissedShot = match.OnlineReplicaHomeMissedShotRevision;
            seenAwayMissedShot = match.OnlineReplicaAwayMissedShotRevision;
        }

        bool? creditedHome = guest ? match.OnlineReplicaGoalCreditedHome
            : match.goalFlowManager?.IsInstructionExpectingHomeTeam();
        int homeGoals = stats.homeTeamStats?.totalGoals ?? 0;
        int awayGoals = stats.awayTeamStats?.totalGoals ?? 0;
        bool foulActive = now - foulStarted < FoulReactionSeconds;
        var nextHome = ResolveReaction(true, creditedHome, homeGoals, awayGoals,
            foulActive, now - homeMissedShotAt < DisappointmentSeconds);
        var nextAway = ResolveReaction(false, creditedHome, homeGoals, awayGoals,
            foulActive, now - awayMissedShotAt < DisappointmentSeconds);
        var nextNeutral = foulActive && !creditedHome.HasValue ? StadiumCrowdReaction.Angry : StadiumCrowdReaction.Ambient;

        bool changed = SetReaction(ref homeReaction, nextHome, homeMissedShotAt, now);
        changed |= SetReaction(ref awayReaction, nextAway, awayMissedShotAt, now);
        changed |= SetReaction(ref neutralReaction, nextNeutral, float.NegativeInfinity, now);
        if (!changed) return;

        foreach (Renderer renderer in animatedSections)
        {
            if (renderer == null) continue;
            renderer.GetPropertyBlock(reactionProperties);
            reactionProperties.SetVector(ReactionId, homeReaction);
            reactionProperties.SetVector(AwayReactionId, awayReaction);
            reactionProperties.SetVector(NeutralReactionId, neutralReaction);
            renderer.SetPropertyBlock(reactionProperties);
        }
    }

    private bool SetReaction(ref Vector4 reaction, StadiumCrowdReaction next, float missedAt, float now)
    {
        bool newIncident = next == StadiumCrowdReaction.Angry && foulStarted > reaction.z
            || next == StadiumCrowdReaction.Disappointment && missedAt > reaction.z;
        if ((StadiumCrowdReaction)reaction.y == next && !newIncident) return false;

        // Built-in shader _Time is relative to the loaded scene.
        reaction = new Vector4(reaction.y, (float)next, now, reaction.z);
        return true;
    }

    public static StadiumCrowdReaction ResolveReaction(bool supportersHome, bool? creditedHome,
        int homeGoals, int awayGoals, bool foulActive = false, bool missedShotActive = false)
    {
        if (creditedHome.HasValue)
            return creditedHome.Value == supportersHome ? StadiumCrowdReaction.Cheer : StadiumCrowdReaction.Ambient;

        if (foulActive) return StadiumCrowdReaction.Angry;
        if (missedShotActive) return StadiumCrowdReaction.Disappointment;

        bool leading = supportersHome ? homeGoals > awayGoals : awayGoals > homeGoals;
        return leading ? StadiumCrowdReaction.Leading : StadiumCrowdReaction.Ambient;
    }

    public static bool SupportsCrowdAnimation(StadiumCrowdSection section)
    {
        if (section?.spectators == null) return false;
        Mesh mesh = section.spectators.GetComponent<MeshFilter>()?.sharedMesh;
        return mesh != null && mesh.HasVertexAttribute(VertexAttribute.TexCoord1)
            && mesh.GetVertexAttributeDimension(VertexAttribute.TexCoord1) == 3;
    }

    // Exact quotas to the nearest whole spectator, then Fisher-Yates shuffle.
    // This uses its own RNG and never advances Unity's gameplay random sequence.
    public static int[] AllocateAndShuffle(int count, int[] percentages, System.Random random)
    {
        int sum = 0;
        foreach (int percentage in percentages) sum += percentage;
        if (sum != 100) throw new ArgumentException("Crowd percentages must total 100.");
        var quotas = new int[percentages.Length];
        var remainders = new int[percentages.Length];
        int assigned = 0;
        for (int i = 0; i < quotas.Length; i++)
        {
            quotas[i] = count * percentages[i] / 100;
            remainders[i] = count * percentages[i] % 100;
            assigned += quotas[i];
        }
        while (assigned < count)
        {
            int best = 0;
            for (int i = 1; i < quotas.Length; i++) if (remainders[i] > remainders[best]) best = i;
            quotas[best]++; remainders[best] = -1; assigned++;
        }
        var result = new int[count];
        int cursor = 0;
        for (int i = 0; i < quotas.Length; i++)
            for (int j = 0; j < quotas[i]; j++) result[cursor++] = i;
        for (int i = count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (result[i], result[j]) = (result[j], result[i]);
        }
        return result;
    }

    private static TokenKitInstructionPalette ClubKit(string kit) =>
        TokenKitCatalog.ResolveInstructionPalette(kit, Hex("244B8A"), Color.white);

    public static TokenKitInstructionPalette NationalKit(string nation, bool alternate)
    {
        // Explicit clothing palettes requested by the designer. Token artwork has
        // different accent colours (e.g. Germany's gold stripe), so leave it alone.
        string name = (nation ?? string.Empty).Trim();
        if (name.Equals("Germany", StringComparison.OrdinalIgnoreCase))
            return new TokenKitInstructionPalette(alternate ? Hex("4CA76F") : Hex("E6E6E6"), alternate ? Hex("E6E6E6") : Hex("1A1A18"));
        if (name.Equals("Netherlands", StringComparison.OrdinalIgnoreCase))
            return new TokenKitInstructionPalette(alternate ? Hex("E6E6E6") : Hex("EF782E"), alternate ? Hex("EF782E") : Hex("E6E6E6"));

        string expected = alternate ? name + " Away" : name;
        foreach (var preset in TokenKitCatalog.GetAllPresets())
            if (string.Equals(preset.DisplayName, expected, StringComparison.OrdinalIgnoreCase))
                return TokenKitCatalog.GetInstructionPalette(preset.Style);
        // A nation without an alternate uses reversed main colours, never the
        // selected match/token kit or its opponent's identity.
        return alternate ? Swap(NationalKit(name, false)) : ClubKit(name);
    }

    private static TokenKitInstructionPalette Swap(TokenKitInstructionPalette palette) => new(palette.Secondary, palette.Primary);
    private static Color Hex(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out Color result); return result; }
    private static Color RandomSeatColour(System.Random random)
    {
        string[] colours = {"244B8A", "8B282B", "3B6948", "C19A3A", "64527C", "68777D"};
        return Hex(colours[random.Next(colours.Length)]);
    }

    public void ClearColours()
    {
        foreach (var section in sections)
        {
            if (section.seats != null) section.seats.SetPropertyBlock(null);
            if (section.spectators != null) section.spectators.SetPropertyBlock(null);
        }
        foreach (var texture in outfitTextures)
            if (texture != null) { if (Application.isPlaying) Destroy(texture); else DestroyImmediate(texture); }
        outfitTextures.Clear();
        applied = false;
        animatedSections.Clear();
        homeReaction = awayReaction = neutralReaction = Vector4.zero;
        foulStarted = homeMissedShotAt = awayMissedShotAt = float.NegativeInfinity;
        seenHomeMissedShot = MatchManager.Instance?.OnlineReplicaHomeMissedShotRevision ?? 0;
        seenAwayMissedShot = MatchManager.Instance?.OnlineReplicaAwayMissedShotRevision ?? 0;
        seenOnlineFoulSequence = MatchManager.Instance?.OnlineReplicaFoulSequence ?? 0;
    }

    private void OnDestroy() => ClearColours();
}
