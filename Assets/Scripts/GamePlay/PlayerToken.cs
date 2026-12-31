using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System;

public class PlayerToken : MonoBehaviour
{
    public bool isAttacker;   // Flag to identify if this is an attacker
    public bool isHomeTeam;  // Whether the token belongs to the home team
    public HexCell currentHex { get; private set; }   // Reference to the current hex this token occupies
    public bool IsDribbler => isAttacker && currentHex == ball?.GetCurrentHex();
    private bool _isGk = false;
    public bool isGk => _isGk;
    public bool IsGoalKeeper => isGk;
    private int movementDepth;
    public bool IsMoving => movementDepth > 0;

    // Scopes also release on iterator disposal and keep overlapping animations
    // from marking a token stationary before its final movement has completed.
    public IDisposable TrackMovement() => new TokenMovementScope(this);

    private sealed class TokenMovementScope : IDisposable
    {
        private PlayerToken token;
        public TokenMovementScope(PlayerToken token) { this.token = token; token.movementDepth++; }
        public void Dispose()
        {
            if (token == null) return;
            token.movementDepth = Mathf.Max(0, token.movementDepth - 1);
            token = null;
        }
    }
    [SerializeField] private bool isDribblerDebug;
    [SerializeField] private HexCell occupiedHexDebug;
    private static Ball ball;
    public string playerName;
    public int jerseyNumber;
    internal int? CampaignSlot { get; set; }
    internal int FormationSlot => CampaignSlot ?? jerseyNumber;
    public int pace;
    public int dribbling;
    public int highPass;
    public int resilience;
    public int heading; // Only for outfielders
    public int shooting; // Only for outfielders
    public int tackling; // Only for outfielders
    public int aerial; // Only for goalkeepers
    public int saving; // Only for goalkeepers
    public int handling; // Only for goalkeepers
    public bool isBooked { get; private set; } = false;
    public bool isInjured { get; private set; } = false;
    public bool isSentOff { get; private set; } = false;
    public bool requiresSubstitution { get; set; } = false;
    public bool isPlaying { get; private set; } = true;
    public bool wasSubbedOff { get; private set; } = false;
    public bool wasSubbedOn { get; private set; } = false;
    public bool IsCurrentPlayingToken => isPlaying && currentHex != null && !wasSubbedOff;
    void Awake()
    {
        // Debug.Log($"{name}: PlayerToken Awake called");
        known = null;
    }
    private void Update()
    {
        isDribblerDebug = IsDribbler;
        occupiedHexDebug = currentHex;
    }
    private static PlayerToken[] known;

    /// <summary>
    /// Every player in the loaded scenes, on the pitch or not, as a search of the scenes finds them. The search takes about
    /// 5 ms in Room, so it is only repeated after a player was made or removed or a scene was loaded.
    /// </summary>
    public static IReadOnlyList<PlayerToken> InLoadedScenes()
    {
        // Edit mode does not wake players up, so nothing would tell about a new one.
        if (!Application.isPlaying) return FindObjectsByType<PlayerToken>(FindObjectsInactive.Include);
        // A player who was never awake is removed without OnDestroy.
        if (known == null || Array.Exists(known, token => token == null))
            known = FindObjectsByType<PlayerToken>(FindObjectsInactive.Include);
        return known;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void SearchAgainAfterSceneChanges()
    {
        known = null;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode) => known = null;
    private void OnDestroy() => known = null;

    public static void SetBallReference(Ball ballReference)
    {
        ball = ballReference;
        Debug.Log($"Ball reference set in PlayerToken. Ball Hex: {ball?.GetCurrentHex()?.coordinates}");
    }
    
    // Get the current hex the token is on
    public HexCell GetCurrentHex()
    {
        if (currentHex == null)
        {
            // Debug.LogError($"Token {name} has no current hex assigned!");
        }
        else
        {
            // Debug.Log($"Token {name} is on Hex {currentHex.name}");
        }
        return currentHex;
    }

    // Set the hex where the token will be located
    public void SetCurrentHex(HexCell newHex)
    {
        if (newHex == currentHex)
        {
            if (currentHex != null && currentHex.occupyingToken == null)
            {
                currentHex.occupyingToken = this;
            }

            if (currentHex != null)
            {
                UpdateTeamStatusBasedOnHex();
            }
            UpdateDribblerStatus();
            return;
        }

        HexCell previousHex = currentHex;
        if (currentHex != null)
        {
            if (currentHex.occupyingToken == this) // Ensure it only clears itself
            {
                currentHex.occupyingToken = null;
                if (isAttacker)
                {
                    currentHex.isAttackOccupied = false;
                }
                else
                {
                    currentHex.isDefenseOccupied = false;
                }
            }
            else if (currentHex.occupyingToken != null)
            {
                Debug.LogWarning($"Hex {currentHex.coordinates} does not have {name} as its occupying token!");
            }
        }

        if (newHex != null)
        {
            if (newHex.occupyingToken == null) // Check if the new hex is empty
            {
                newHex.occupyingToken = this;
            }
            else
            {
                Debug.LogWarning($"For token: {name}; Hex {newHex.coordinates} is already occupied by {newHex.occupyingToken.name}!");
            }
        }

        currentHex = newHex;  // Assign the new hex to the token
        if (currentHex != null)
        {
            UpdateTeamStatusBasedOnHex();  // Update isAttacker based on the hex status
        }
        UpdateDribblerStatus(); // Ensure dribbler status is recalculated
        MatchManager.Instance?.RecordTokenMove(this, previousHex, newHex, "set_current_hex");
    }

    public void ApplySetupSwapHex(HexCell newHex, string movementType)
    {
        HexCell previousHex = currentHex;
        currentHex = newHex;
        if (currentHex != null)
        {
            UpdateTeamStatusBasedOnHex();
        }
        UpdateDribblerStatus();
        MatchManager.Instance?.RecordTokenMove(this, previousHex, newHex, movementType);
    }

    public void MarkAsStarter()
    {
        isPlaying = true;
        wasSubbedOff = false;
        wasSubbedOn = false;
        gameObject.SetActive(true);
    }

    public void MarkAsBench()
    {
        SetCurrentHex(null);
        isPlaying = false;
        wasSubbedOff = false;
        wasSubbedOn = false;
        gameObject.SetActive(true);
    }

    public void MarkSubbedOn()
    {
        isPlaying = true;
        wasSubbedOn = true;
        gameObject.SetActive(true);
    }

    public void MarkSubbedOff()
    {
        SetCurrentHex(null);
        isPlaying = false;
        wasSubbedOff = true;
        requiresSubstitution = false;
        gameObject.SetActive(false);
    }

    public void MarkSubbedOffToBench(Vector3 benchPosition)
    {
        SetCurrentHex(null);
        isPlaying = false;
        wasSubbedOff = true;
        requiresSubstitution = false;
        transform.position = benchPosition;
        gameObject.SetActive(true);
    }

    public void MarkSentOff(Vector3? sentOffPosition = null)
    {
        if (!isSentOff) MatchEventAnnouncements.Publish(MatchBannerEvent.RedCard, playerName);
        HexCell sentOffHex = currentHex;
        ClearSentOffHex(sentOffHex);
        SetCurrentHex(null);
        ClearSentOffHex(sentOffHex);

        isPlaying = false;
        isSentOff = true;
        requiresSubstitution = false;
        if (sentOffPosition.HasValue)
        {
            transform.position = sentOffPosition.Value;
        }
        gameObject.SetActive(false);
        Debug.Log($"{playerName} (Jersey {jerseyNumber}) has been sent off. Token deactivated.");
    }

    private void ClearSentOffHex(HexCell hex)
    {
        if (hex == null)
        {
            return;
        }

        hex.occupyingToken = null;
        hex.isAttackOccupied = false;
        hex.isDefenseOccupied = false;
        hex.ResetHighlight();
    }

    public void ConvertToGK()
    {
        _isGk = true;
        saving = 0;
        aerial = 0;
        handling = 0;
        shooting = 0;
        heading = 0;
        Debug.Log($"{playerName} (Jersey {jerseyNumber}) is now acting as goalkeeper. Stats adjusted: Saving=0, Aerial=0, Handling=0, Shooting=0, Heading=0. Retained: Pace={pace}, Dribbling={dribbling}, HighPass={highPass}, Resilience={resilience}");
    }

    public void ClearSubstitutionRequirement()
    {
        requiresSubstitution = false;
    }

    public void RestoreRuntimeState(RoomTokenSnapshot snapshot, HexCell restoredHex, Vector3 inactivePosition)
    {
        if (snapshot == null)
        {
            return;
        }

        isHomeTeam = snapshot.teamSide == "Home";
        playerName = snapshot.playerName;
        jerseyNumber = snapshot.jerseyNumber;
        CampaignSlot = snapshot.campaignSlot ?? CampaignSlot;
        isAttacker = snapshot.isAttacker;
        isBooked = snapshot.isBooked;
        isInjured = snapshot.isInjured;
        isSentOff = snapshot.isSentOff;
        requiresSubstitution = snapshot.requiresSubstitution;
        isPlaying = snapshot.isPlaying;
        wasSubbedOff = snapshot.wasSubbedOff;
        wasSubbedOn = snapshot.wasSubbedOn;
        _isGk = snapshot.isGoalKeeper;

        pace = snapshot.pace;
        dribbling = snapshot.dribbling;
        highPass = snapshot.highPass;
        resilience = snapshot.resilience;
        heading = snapshot.heading;
        shooting = snapshot.shooting;
        tackling = snapshot.tackling;
        aerial = snapshot.aerial;
        saving = snapshot.saving;
        handling = snapshot.handling;

        if (restoredHex != null)
        {
            Vector3 hexCenter = restoredHex.GetHexCenter();
            transform.position = new Vector3(hexCenter.x, 0.2f, hexCenter.z);
            SetCurrentHex(restoredHex);
        }
        else
        {
            SetCurrentHex(null);
            transform.position = inactivePosition;
        }

        gameObject.SetActive(!isSentOff && (isPlaying || !wasSubbedOff || restoredHex == null));
        UpdateDribblerStatus();
    }

    public void UpdateDribblerStatus()
    {
        isDribblerDebug = isAttacker && currentHex == ball?.GetCurrentHex();
        // Debug.Log($"{name}: IsAttacker = {isAttacker}, OccupiedHex = {currentHex?.coordinates}, BallHex = {ball?.GetCurrentHex()?.coordinates}, IsDribbler = {isDribblerDebug}");
    }

    // Update isAttacker based on the current hex state
    private void UpdateTeamStatusBasedOnHex()
    {
        if (currentHex == null)
        {
            return;
        }

        if (currentHex.isAttackOccupied)
        {
            isAttacker = true;
        }
        else if (currentHex.isDefenseOccupied)
        {
            isAttacker = false;
        }
    }

    // Method to set attributes from RosterPlayer
    public void InitializeAttributesFromRoster(MatchManager.RosterPlayer rosterPlayer, int jersey)
    {
        known = null; // Made under a hidden parent, a player does not wake up.
        playerName = rosterPlayer.name;
        jerseyNumber = jersey;
        pace = rosterPlayer.pace;
        dribbling = rosterPlayer.dribbling;
        highPass = rosterPlayer.highPass;
        resilience = rosterPlayer.resilience;

        // Outfielder-specific attributes
        heading = rosterPlayer.heading;
        shooting = rosterPlayer.shooting;

        _isGk = rosterPlayer.isGoalkeeper ?? (jersey == 1 || jersey == 12);
        tackling = _isGk ? rosterPlayer.saving : rosterPlayer.tackling;

        // Goalkeeper-specific attributes
        aerial = rosterPlayer.aerial;
        saving = rosterPlayer.saving;
        handling = rosterPlayer.handling;
        
        
        // Debug.Log($"Initialized attributes for {playerName} (Jersey {jerseyNumber}): Pace: {pace}, Dribbling: {dribbling}, HighPass: {highPass}, Resilience: {resilience}"
        //   + $", Heading: {heading}, Shooting: {shooting}, Tackling: {tackling}, Aerial: {aerial}, Saving: {saving}, Handling: {handling}");
        // TestBookAndInjureTokens();  // Test booking and injuring tokens
    }

    /// <summary>
    /// Method to handle booking the player with a yellow card.
    /// </summary>
    public void ReceiveYellowCard()
    {
        if (!isBooked)
        {
            isBooked = true;
            MatchEventAnnouncements.Publish(MatchBannerEvent.YellowCard, playerName);
            Debug.Log($"{name} has been booked with a yellow card.");
        }
        else
        {
            Debug.LogWarning($"{name} receives a second yellow and is sent off.");
            MatchEventAnnouncements.Publish(MatchBannerEvent.SecondYellow, playerName);
            isSentOff = true;
            MarkSentOff();
        }
    }

    /// <summary>
    /// Method to handle when the player is injured.
    /// </summary>
    public void ReceiveInjury()
    {
        if (!isInjured)
        {
            isInjured = true;
            MatchEventAnnouncements.Publish(MatchBannerEvent.Injury, playerName);
            Debug.Log($"{name} has been injured.");
            // Optional: Disable token movement or remove the player from the field
            HandleInjury();
        }
        else
        {
            Debug.LogWarning($"{name} suffers a second injury and now requires substitution.");
            MatchEventAnnouncements.Publish(MatchBannerEvent.SecondInjury, playerName);
            requiresSubstitution = true;
            MatchManager.Instance?.HandleDoubleInjuredToken(this);
        }
    }

    private void HandleInjury()
    {
        // Example logic for injury (customize as needed)
        pace = Mathf.Max(0, pace - 1);
        dribbling = Mathf.Max(0, dribbling - 1);
        heading = Mathf.Max(0, heading - 1);
        highPass = Mathf.Max(0, highPass - 1);
        resilience = Mathf.Max(0, resilience - 1);
        shooting = Mathf.Max(0, shooting - 1);
        tackling = Mathf.Max(0, tackling - 1);
        aerial = Mathf.Max(0, aerial - 1);
        saving = Mathf.Max(0, saving - 1);
        handling = Mathf.Max(0, handling - 1);
        Debug.Log($"{name}'s attributes after injury: Heading={heading}, Dribbling={dribbling}, Tackling={tackling}, Pace={pace}, HighPass={highPass}, Shooting={shooting}, Resilience={resilience}");
    }

    public void TestBookAndInjureTokens()
    {
        PlayerToken cafferata = FindPlayerTokenByNameOrID("2. Cafferata"); // Adjust this to your token identification logic
        PlayerToken nazef = FindPlayerTokenByNameOrID("6. Nazef");

        // Check if the tokens were found
        if (cafferata == null)
        {
            Debug.LogError("Token 2. Cafferata not found!");
            return;
        }

        if (nazef == null)
        {
            Debug.LogError("Token 6. Nazef not found!");
            return;
        }

        // Book Cafferata
        Debug.Log($"Booking {cafferata.name}...");
        cafferata.ReceiveYellowCard();
        Debug.Log($"{cafferata.name} is now booked: {cafferata.isBooked}");

        // Injure Nazef
        Debug.Log($"Injuring {nazef.name}...");
        nazef.ReceiveInjury();
        Debug.Log($"{nazef.name} is now injured: {nazef.isInjured}");
    }

    // Helper method to find a token (example implementation, adjust to your game's logic)
    private PlayerToken FindPlayerTokenByNameOrID(string nameOrID)
    {
        PlayerToken[] allTokens = FindObjectsByType<PlayerToken>();
        foreach (var token in allTokens)
        {
            if (token.name == nameOrID) // Adjust based on your identifier
            {
                return token;
            }
        }
        return null;
    }

    public IEnumerator JumpToHex(HexCell targetHex)
    {
        if (targetHex == null)
        {
            Debug.LogError("Target Hex is null. Cannot move token.");
            yield break;
        }

        using var movement = TrackMovement();
        // Get starting and target positions
        Vector3 startPosition = transform.position;
        Vector3 targetPosition = targetHex.GetHexCenter();

        // Adjust target Y to ensure consistent ground level
        targetPosition.y = Mathf.Max(targetPosition.y, startPosition.y);

        // Debug.Log($"Starting movement. Initial Y: {startPosition.y}, Target Y: {targetPosition.y}");

        float travelDuration = 1.0f;
        float elapsedTime = 0;
        float jumpHeight = 1.0f;

        while (elapsedTime < travelDuration)
        {
            elapsedTime += Time.deltaTime;
            float progress = elapsedTime / travelDuration;

            // Linear movement
            Vector3 flatPosition = Vector3.Lerp(startPosition, targetPosition, progress);

            // Add jump effect
            flatPosition.y += jumpHeight * Mathf.Sin(Mathf.PI * progress);

            transform.position = flatPosition;
            GameClock.SkipAhead(travelDuration - elapsedTime);
            yield return null;
        }

        // Snap to target position
        transform.position = targetPosition;
        // currentHex = targetHex;
        SetCurrentHex(targetHex);
        targetHex.ResetHighlight();

        // Debug.Log($"{name} moved to {targetHex.coordinates}, final position: {transform.position}");
    }

    public static PlayerToken GetPlayerTokenByName(string playerName)
{
    PlayerToken[] allTokens = FindObjectsByType<PlayerToken>();
    foreach (var token in allTokens)
    {
        if (token.playerName == playerName || token.name == playerName)
        {
            return token;
        }
    }

    Debug.LogWarning($"❌ PlayerToken with name '{playerName}' not found.");
    return null;
}
}
