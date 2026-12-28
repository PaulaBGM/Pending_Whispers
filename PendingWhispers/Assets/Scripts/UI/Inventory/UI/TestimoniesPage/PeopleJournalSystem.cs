using System.Collections.Generic;
using UnityEngine;
using Inventory.Model;

public class PeopleJournalSystem : BaseSingleton<PeopleJournalSystem>
{
    protected override bool PersistAcrossScenes => true;

    [SerializeField] private TestimonyEventChannelSO onTestimonyRegistered;

    // ---------------- PERFILES POR FLAG ----------------
    // Un personaje aparece en el diario en cuanto se consigue su flag (p. ej. el onEnterFlags
    // del nodo donde se le menciona), aunque todavía no haya dado ningún testimonio.
    [System.Serializable]
    public class PersonProfile
    {
        [Tooltip("Exactamente el Display Name del personaje en sus DialogueData, " +
                 "para que sus testimonios se sumen a esta misma ficha.")]
        public string personName;
        public Sprite portrait;
        [TextArea(2, 5)] public string profileText;
        [Tooltip("Flag que añade el personaje al diario.")]
        public FlagSO unlockFlag;
    }

    [Header("Perfiles que aparecen al conseguir su flag")]
    [SerializeField] private List<PersonProfile> profiles = new();

    private bool listeningForProfiles;

    private readonly List<PersonJournalEntry> entries = new();
    private readonly Dictionary<string, PersonJournalEntry> entriesByName = new();
    private readonly HashSet<TestimonyItemSO> seenLines = new();

    private void OnEnable()
    {
        if (onTestimonyRegistered == null)
        {
            return;
        }

        onTestimonyRegistered.OnRaised += AddEntry;
    }

    private void AddEntry(TestimonyEntry entry)
    {
        AddEntry(entry.Name, entry.Portrait, entry.Dialogue, entry.TestimonyItem);
    }

    private void OnDisable()
    {
        if (onTestimonyRegistered != null)
        {
            onTestimonyRegistered.OnRaised -= AddEntry;
        }
    }

    private void Start()
    {
        if (Instance != this)
            return;

        if (GameProgress.Instance != null)
        {
            GameProgress.Instance.OnFlagAdded += HandleFlagAdded;
            listeningForProfiles = true;
        }

        SyncProfiles();
    }

    protected override void OnDestroy()
    {
        if (listeningForProfiles && GameProgress.Instance != null)
            GameProgress.Instance.OnFlagAdded -= HandleFlagAdded;

        base.OnDestroy();
    }

    private void HandleFlagAdded(FlagSO flag)
    {
        if (flag == null)
            return;

        foreach (PersonProfile profile in profiles)
            if (profile != null && profile.unlockFlag == flag)
                AddProfile(profile);
    }

    /// <summary>
    /// Añade los perfiles cuyo flag ya se tiene. Hace falta al cargar partida: RestoreFlags
    /// no lanza OnFlagAdded, así que se comprueba también cada vez que se piden las entradas.
    /// </summary>
    private void SyncProfiles()
    {
        if (GameProgress.Instance == null)
            return;

        foreach (PersonProfile profile in profiles)
            if (profile != null && GameProgress.Instance.HasFlag(profile.unlockFlag))
                AddProfile(profile);
    }

    private void AddProfile(PersonProfile profile)
    {
        if (string.IsNullOrEmpty(profile.personName))
            return;

        if (entriesByName.TryGetValue(profile.personName, out PersonJournalEntry existing))
        {
            if (string.IsNullOrEmpty(existing.profileText))
                existing.profileText = profile.profileText;
            if (existing.portrait == null)
                existing.portrait = profile.portrait;
            return;
        }

        PersonJournalEntry entry = new PersonJournalEntry
        {
            id = profile.personName,
            personName = profile.personName,
            portrait = profile.portrait,
            profileText = profile.profileText,
            shortDialogue = "",
            fullDialogue = "",
            dialogues = new List<string>(),
            testimonies = new List<TestimonyItemSO>()
        };

        entries.Add(entry);
        entriesByName[profile.personName] = entry;
    }
    public void AddEntry(string name, Sprite portrait, string dialogue, TestimonyItemSO testimonyItem)
    {
        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(dialogue))
            return;

        string npcId = name;
        string lineKey = GetLineKey(name, dialogue);

        if (!seenLines.Add(testimonyItem))
            return;

        if (entriesByName.TryGetValue(name, out PersonJournalEntry existing))
        {
            if (existing.dialogues == null)
                existing.dialogues = new List<string>();

            if (existing.testimonies == null)
                existing.testimonies = new List<TestimonyItemSO>();

            existing.dialogues.Add(dialogue);

            existing.shortDialogue = Trim(dialogue);
            existing.fullDialogue = BuildFullDialogue(existing.dialogues);

            existing.testimonies.Add(testimonyItem);

            // Si la primera frase llegó sin retrato, se completa con la primera que lo traiga.
            if (existing.portrait == null && portrait != null)
                existing.portrait = portrait;

            return;
        }

        PersonJournalEntry entry = new PersonJournalEntry
        {
            id = npcId,
            personName = name,
            portrait = portrait,
            shortDialogue = Trim(dialogue),
            dialogues = new List<string> { dialogue },
            testimonies = new List<TestimonyItemSO> { testimonyItem },
            fullDialogue = dialogue
        };

        entries.Add(entry);
        entriesByName[name] = entry;
    }

    public bool HasTestimony(TestimonyItemSO testimony)
    {
        if (testimony == null)
            return false;

        return seenLines.Contains(testimony);
    }

    private string GetLineKey(string name, string dialogue)
    {
        return name + "|" + dialogue.Trim();
    }

    private string BuildFullDialogue(List<string> dialogues)
    {
        if (dialogues == null || dialogues.Count == 0)
            return "";

        return string.Join("\n\n• ", dialogues);
    }

    private string Trim(string text)
    {
        if (string.IsNullOrEmpty(text))
            return "";

        return text.Length > 120 ? text.Substring(0, 120) + "..." : text;
    }

    public List<PersonJournalEntry> GetEntries()
    {
        SyncProfiles();
        return entries;
    }
}