using UnityEngine;

public class CaseManager : BaseSingleton<CaseManager>
{
    [SerializeField] private CaseData currentCaseData;
    [SerializeField] private CaseOutcomeEventChannelSO onCaseResolved;

    [Tooltip("Evento que resuelve el caso actual (lo lanzan los dialogos finales). " +
             "Si se deja vacio, se usa el GameEventSO llamado \"ResolveCurrentCase\".")]
    [SerializeField] private GameEventSO resolveCaseEvent;
    private const string ResolveCaseEventName = "ResolveCurrentCase";

    private CaseRuntime currentCase;

    protected override void Awake()
    {
        base.Awake();

        if (Instance != this)
            return;

        if (currentCaseData != null)
            LoadCase(currentCaseData);
    }

    private void Start()
    {
        if (Instance != this)
            return;

        if (GameProgress.Instance != null)
            GameProgress.Instance.OnFlagAdded += HandleFlagAdded;

        // Cada escena trae su propio --GAMESYSTEMS-- con un CaseManager que se destruye por ser
        // duplicado, y los GameEventListener de la escena llamaban a TryResolveCase sobre ESE
        // (ya destruido): el caso nunca se resolvia y no llegaba EndCase1. Por eso el CaseManager
        // que persiste escucha el evento directamente.
        GameEventSO.AnyRaised += HandleGameEvent;
    }

    private void HandleGameEvent(GameEventSO evt)
    {
        bool isResolveEvent = resolveCaseEvent != null
            ? evt == resolveCaseEvent
            : evt != null && evt.name == ResolveCaseEventName;

        if (isResolveEvent)
            TryResolveCase();
    }

    protected override void OnDestroy()
    {
        GameEventSO.AnyRaised -= HandleGameEvent;

        if (GameProgress.Instance != null)
            GameProgress.Instance.OnFlagAdded -= HandleFlagAdded;

        base.OnDestroy();
    }

    public void LoadCase(CaseData data)
    {
        if (data == null)
            return;

        currentCaseData = data;
        currentCase = new CaseRuntime(data);

        CaseJournalSystem.Instance?.TryAddCase(currentCase);
    }

    private void HandleFlagAdded(FlagSO flag)
    {
        if (currentCase == null || flag == null)
            return;

        foreach (var clue in currentCase.data.requiredClues)
        {
            if (clue == flag)
            {
                currentCase.AddClue(clue);
                break;
            }
        }
    }

    public void ResolveCurrentCase()
    {
        TryResolveCase();
    }

    public void TryResolveCase()
    {
        if (currentCase == null)
        {
            Debug.Log("[Case] Se pidio resolver el caso, pero no hay ningun caso cargado.");
            return;
        }

        if (currentCase.isResolved)
            return;

        if (!currentCase.CanResolve())
        {
            var missing = new System.Collections.Generic.List<string>();
            foreach (var clue in currentCase.data.requiredClues)
                if (clue != null && !GameProgress.Instance.HasFlag(clue))
                    missing.Add(clue.name);
            Debug.Log($"[Case] '{currentCase.data.caseTitle}' no se puede resolver. Faltan estas pistas: {string.Join(", ", missing)}");
            UIGameEvents.RaiseFeedback("Faltan pistas...");
            return;
        }

        EvaluateOutcomes();
    }

    private void EvaluateOutcomes()
    {
        foreach (var outcome in currentCase.data.outcomes)
        {
            if (GameProgress.Instance.HasAllFlags(outcome.requiredFlags))
            {
                ApplyOutcome(outcome);
                return;
            }
        }

        Debug.Log($"[Case] '{currentCase.data.caseTitle}': ningun outcome cumple sus requiredFlags.");
        UIGameEvents.RaiseFeedback("No has llegado a ninguna conclusión clara...");
    }

    private void ApplyOutcome(CaseOutcome outcome)
    {
        currentCase.isResolved = true;
        currentCase.chosenOutcome = outcome.outcomeID;

        if (outcome.resultingFlags != null)
        {
            foreach (var flag in outcome.resultingFlags)
            {
                if (flag != null)
                    GameProgress.Instance.AddFlag(flag);
            }
        }

        if (outcome.reputationReward != 0)
            ReputationManager.Instance?.AddReputation(outcome.reputationReward);

        currentCase.Resolve();

        onCaseResolved?.Raise(outcome);

        UIGameEvents.RaiseFeedback(outcome.feedbackText);

        Debug.Log($"[Case] Resolved '{currentCase.data.caseTitle}' -> Outcome: {outcome.outcomeID}");
    }
    public void RestoreCurrentCase(CaseData data, CaseRuntime runtime)
    {
        currentCaseData = data;
        currentCase = runtime;

        if (currentCase == null && data != null)
        {
            currentCase = new CaseRuntime(data);
            CaseJournalSystem.Instance?.TryAddCase(currentCase);
        }
    }
    public CaseRuntime GetCurrentCase() => currentCase;

    public CaseData GetCurrentCaseData() => currentCaseData;
}