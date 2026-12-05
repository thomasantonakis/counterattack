using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using UnityEngine;

public sealed class CampaignSave
{
    internal const int CurrentVersion = 2;

    public int Version { get; set; }
    public DateTime CreatedUtc { get; set; }
    public CampaignSetup Setup { get; set; }
    public CampaignRoster[] Rosters { get; set; }
    public CampaignCalendar Calendar { get; set; }
    public int[] DefaultLineup { get; set; }
    public int CurrentMatchDay { get; set; } = -1;
    // Team index, then the player's original shirt number.
    public Dictionary<int, Dictionary<int, CampaignPlayerStatistics>> PlayerStats { get; set; } = new();
}

public sealed class CampaignRoster
{
    public string TeamName { get; set; }
    public Dictionary<int, CampaignRosterPlayer> Players { get; set; }
}

public sealed class CampaignRosterPlayer : MatchManager.RosterPlayer
{
    public string Country { get; set; }
    public string Type { get; set; }
}

public sealed class CampaignSaveStore
{
    private static readonly object WriteGate = new();
    private static readonly JsonSerializerSettings Settings = new()
    {
        ContractResolver = new CamelCasePropertyNamesContractResolver(),
        TypeNameHandling = TypeNameHandling.None
    };

    public string FolderPath { get; }

    public CampaignSaveStore() : this(Path.Combine(Application.persistentDataPath, "SavedCampaigns")) { }

    public CampaignSaveStore(string folderPath) => FolderPath = folderPath;

    public Guid Create(CampaignSetup setup, CampaignDraft draft, out CampaignSave save)
    {
        if (CampaignDraft.NeedsDraft(setup.Format) ? draft?.IsConfirmed != true : draft != null)
            throw new InvalidDataException("This campaign does not have a finalized setup and roster.");

        save = new CampaignSave
        {
            Version = CampaignSave.CurrentVersion,
            CreatedUtc = DateTime.UtcNow,
            Setup = setup,
            Rosters = draft?.Teams.Select(CaptureRoster).ToArray() ?? Array.Empty<CampaignRoster>()
        };
        return WriteNewSlot(save);
    }

    internal Guid CreateWithSameDraft(CampaignSave completedSeason, out CampaignSave save)
    {
        save = new CampaignSave
        {
            Version = CampaignSave.CurrentVersion,
            CreatedUtc = DateTime.UtcNow,
            Setup = completedSeason.Setup,
            Rosters = completedSeason.Rosters,
            DefaultLineup = completedSeason.DefaultLineup?.ToArray()
        };
        return WriteNewSlot(save);
    }

    private Guid WriteNewSlot(CampaignSave save)
    {
        EntitlementManager.Instance.RefreshCommercialOwnership();
        string error = OfflineContentAccess.CampaignCreationError(save.Setup);
        if (error.Length > 0) throw new InvalidDataException(error);
        if (OfflineContentAccess.Enabled)
        {
            var allowed = OfflineContentAccess.LoadCampaignDraftPool()
                .Select(card => (card.name, card.country, card.type, card.goalkeeper)).ToHashSet();
            if (save.Rosters.SelectMany(roster => roster.Players).Any(entry =>
            {
                var player = entry.Value;
                bool goalkeeper = player.isGoalkeeper ?? CampaignDraft.IsGoalkeeperJersey(entry.Key);
                return !allowed.Contains((player.name, player.Country, player.Type, goalkeeper));
            }))
                throw new InvalidDataException("A roster contains unavailable DLC cards. Return to setup and draft an eligible roster.");
        }

        save.Calendar = BuildCalendar(save, new System.Random());
        Validate(save);
        Directory.CreateDirectory(FolderPath);
        var slot = Guid.NewGuid();
        Write(SlotPath(slot), save, replace: false);
        return slot;
    }

    public void SaveDefaultLineup(Guid slot, IReadOnlyList<int> jerseys)
    {
        if (!CampaignHubData.IsValidLineup(jerseys))
            throw new InvalidDataException("A lineup must use every shirt once and keep goalkeepers in goalkeeper slots.");

        lock (WriteGate)
        {
            var save = Read(slot);
            save.DefaultLineup = jerseys.ToArray();
            Write(SlotPath(slot), save, replace: true);
        }
    }

    public void Save(Guid slot, CampaignSave save)
    {
        lock (WriteGate)
        {
            string path = SlotPath(slot);
            if (!File.Exists(path)) throw new FileNotFoundException("Campaign save was removed.", path);
            Validate(save);
            Write(path, save, replace: true);
        }
    }

    public void SaveWorkingCopy(Guid slot, CampaignSave save)
    {
        lock (WriteGate)
        {
            if (!File.Exists(SlotPath(slot))) throw new FileNotFoundException("Campaign save was removed.");
            Validate(save);
            string path = WorkingPath(slot);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            Write(path, save, File.Exists(path));
        }
    }

    private static void Write(string destination, CampaignSave save, bool replace)
    {
        string temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                using (var writer = new StreamWriter(stream, new System.Text.UTF8Encoding(false), 4096, leaveOpen: true))
                    writer.Write(JsonConvert.SerializeObject(save, Formatting.Indented, Settings));
                stream.Flush(flushToDisk: true);
            }
            if (replace) File.Replace(temporary, destination, null);
            else File.Move(temporary, destination);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    public CampaignSave Load(Guid slot)
    {
        var save = Read(slot);
        // Keep legacy saves readable, and reconstruct compatible schedules from a stable slot seed.
        if (save.Version == 1 && save.Calendar == null && CampaignScheduleBuilder.SeasonCalendarError(save.Setup).Length == 0)
        {
            try { save.Calendar = BuildCalendar(save, new System.Random(BitConverter.ToInt32(slot.ToByteArray(), 0))); }
            catch (InvalidDataException) { }
        }
        return save;
    }

    private CampaignSave Read(Guid slot)
    {
        var save = JsonConvert.DeserializeObject<CampaignSave>(File.ReadAllText(SlotPath(slot)), Settings);
        Validate(save);
        if (save.Calendar?.MatchDays?.Any(day => day.Fixtures.Any(fixture =>
                !fixture.Kickoff.HasValue || !fixture.Weather.HasValue)) == true)
            CampaignFixtureConditions.Assign(save.Calendar, new System.Random(BitConverter.ToInt32(slot.ToByteArray(), 0)),
                save.CurrentMatchDay);
        return save;
    }

    private static CampaignCalendar BuildCalendar(CampaignSave save, System.Random random) =>
        CampaignScheduleBuilder.Build(save.Setup,
            save.Setup.Format == CampaignFormat.WorldCup ? CreateNewGameManager.LoadInternationalTeamNames()
                : save.Rosters.Select(roster => roster.TeamName).ToArray(), random);

    public IReadOnlyList<(Guid Slot, CampaignSave Save)> Browse(out int unreadable)
    {
        unreadable = 0;
        var saves = new List<(Guid, CampaignSave)>();
        if (!Directory.Exists(FolderPath)) return saves;
        foreach (string file in Directory.EnumerateFiles(FolderPath, "*.json"))
        {
            if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(file), "N", out Guid slot)) continue;
            try { saves.Add((slot, Read(slot))); }
            catch (Exception error) when (IsSaveError(error)) { unreadable++; }
        }
        return saves;
    }

    public void Delete(Guid slot)
    {
        lock (WriteGate)
        {
            File.Delete(SlotPath(slot));
            string working = WorkingPath(slot);
            if (File.Exists(working)) File.Delete(working);
            string matches = Path.Combine(FolderPath, "Matches", slot.ToString("N"));
            if (Directory.Exists(matches)) Directory.Delete(matches, recursive: true);
        }
    }

    internal static bool IsSaveError(Exception error) =>
        error is IOException or UnauthorizedAccessException or JsonException or InvalidDataException;

    private string SlotPath(Guid slot) => Path.Combine(FolderPath, slot.ToString("N") + ".json");

    private string WorkingPath(Guid slot) => Path.Combine(FolderPath, "Working", slot.ToString("N") + ".json");

    private static void Validate(CampaignSave save)
    {
        var setup = save?.Setup;
        if (save == null || (save.Version != 1 && save.Version != CampaignSave.CurrentVersion) || save.CreatedUtc == default
            || (save.Version == CampaignSave.CurrentVersion && save.Calendar?.MatchDays?.Length is not > 0)
            || setup == null || !Enum.IsDefined(typeof(CampaignFormat), setup.Format)
            || string.IsNullOrWhiteSpace(setup.TeamName) || setup.TeamCount < 4 || save.Rosters == null
            || (setup.Format == CampaignFormat.Season && setup.CupDraw == null)
            || save.Rosters.Length != (CampaignDraft.NeedsDraft(setup.Format) ? setup.TeamCount : 0))
            throw new InvalidDataException("Unsupported or incomplete campaign save.");

        foreach (var roster in save.Rosters)
        {
            if (string.IsNullOrWhiteSpace(roster?.TeamName) || roster.Players == null
                || roster.Players.Count != CampaignDraft.SquadSize
                || Enumerable.Range(1, CampaignDraft.SquadSize).Any(jersey =>
                    !roster.Players.TryGetValue(jersey, out var player) || string.IsNullOrWhiteSpace(player?.name)))
                throw new InvalidDataException("Campaign roster is incomplete.");
        }
    }

    private static CampaignRoster CaptureRoster(CampaignDraft.Team team)
    {
        var players = new Dictionary<int, CampaignRosterPlayer>();
        for (int jersey = 1; jersey <= CampaignDraft.SquadSize; jersey++)
        {
            if (CampaignDraft.IsGoalkeeperJersey(jersey))
            {
                var keeper = team.GoalkeeperAt(jersey);
                players.Add(jersey, new CampaignRosterPlayer
                {
                    name = keeper.Name, Country = keeper.Country, Type = keeper.Type, isGoalkeeper = true,
                    pace = keeper.Pace, dribbling = keeper.Dribbling, highPass = keeper.HighPass,
                    resilience = keeper.Resilience, aerial = keeper.Aerial, saving = keeper.Saving,
                    handling = keeper.Handling
                });
            }
            else
            {
                var player = team.OutfielderAt(jersey);
                players.Add(jersey, new CampaignRosterPlayer
                {
                    name = player.Name, Country = player.Country, Type = player.Type, isGoalkeeper = false,
                    pace = player.Pace, dribbling = player.Dribbling, highPass = player.HighPass,
                    resilience = player.Resilience, heading = player.Heading, shooting = player.Shooting,
                    tackling = player.Tackling
                });
            }
        }
        return new CampaignRoster { TeamName = team.Name, Players = players };
    }
}

public static class CampaignSession
{
    public const string HubSceneName = "CampaignHub";
    public static (Guid Slot, CampaignSave Save)? Current { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => Current = null;

    internal static void Open(Guid slot, CampaignSave save)
    {
        Current = (slot, save);
        MenuAudioPlayer.Play(GameplayAudioPool.MenuAdvance);
        UnityEngine.SceneManagement.SceneManager.LoadScene(HubSceneName);
    }
}
