using System;
using System.Collections.Generic;
using UnityEngine;
using Inventory.Model;

public class DialogueManager : BaseSingleton<DialogueManager>
{
    [SerializeField] private TestimonyEventChannelSO onTestimonyRegistered;
    [SerializeField] private BoolEventChannelSO onDialogueStateChannel;

    private DialogueRunner runner;
    private DialogueData currentDialogue;
    private DialogueNode currentNode;
    private NPC currentNPC;
    private DialogueCondition currentDialogueTopic;

    // Static: el DialogueManager vive en un hijo del prefab de UI de cada escena (DontDestroyOnLoad
    // no funciona en hijos), asi que se recrea al cambiar de escena. Antes los temas ya hablados
    // se perdian al ir de las catacumbas a la casa. Partida nueva / cargar lo reinician via Restore.
    private static readonly HashSet<string> seenDialogueTopicKeys = new();

    private PlayerController_Actions player;

    // Vista a la que estamos suscritos para OnEvidenceItemSelected (puede cambiar al cambiar de escena).
    private IDialogueView subscribedView;

    // True mientras el cuadro de dialogo muestra el texto de "prueba incorrecta". Al continuar
    // se vuelve a mostrar el nodo actual (p. ej. el 'hub' con sus opciones) en vez de avanzar.
    private bool showingWrongEvidenceFeedback;

    private void OnEnable()
    {
        PlayerController_Actions.OnPlayerSpawned += SetPlayer;
    }

    private void OnDisable()
    {
        PlayerController_Actions.OnPlayerSpawned -= SetPlayer;
    }

    private void Start()
    {
        player ??= FindFirstObjectByType<PlayerController_Actions>();
    }

    private void SetPlayer(PlayerController_Actions p)
    {
        player = p;
    }

    public void StartDialogue(DialogueData dialogue, NPC npc, DialogueCondition dialogueTopic = null)
    {
        if (dialogue == null)
        {
            Debug.LogError("[DialogueManager] Dialogue es NULL");
            return;
        }

        currentNPC = npc;
        currentDialogueTopic = dialogueTopic;

        SetDialogueActive(true);

        currentDialogue = dialogue;
        runner = new DialogueRunner(dialogue);
        currentNode = runner.Start();

        if (currentNode == null)
        {
            // Sin nodo 'start' no hay nada que mostrar: se cierra en vez de dejar al jugador bloqueado.
            Debug.LogError($"[DialogueManager] '{dialogue.name}' no tiene nodo 'start'. Se cierra el dialogo.");
            EndDialogue();
            return;
        }

        ShowNode(currentNode);
    }

    public void GoToNode(string nodeID)
    {
        if (runner == null)
        {
            Debug.LogError("[DialogueManager] Runner es NULL");
            return;
        }

        DialogueNode next = runner.Next(nodeID);

        if (next == null)
        {
            // Un nextNodeID que apunta a un nodo inexistente dejaba el dialogo abierto sin forma
            // de avanzar (el jugador no podia moverse). Ahora se cierra y se avisa en consola.
            string dialogueName = currentDialogue != null ? currentDialogue.name : "?";
            Debug.LogError($"[DialogueManager] '{dialogueName}': el nodo '{nodeID}' no existe " +
                           $"(lo pide '{currentNode?.id}'). Se cierra el dialogo.");
            EndDialogue();
            return;
        }

        currentNode = next;
        ShowNode(currentNode);
    }

    public void Next()
    {
        if (currentNode == null)
        {
            Debug.LogError("[DialogueManager] currentNode es NULL");
            return;
        }

        if (showingWrongEvidenceFeedback)
        {
            showingWrongEvidenceFeedback = false;
            ShowNode(currentNode, replay: true);
            return;
        }

        if (!string.IsNullOrEmpty(currentNode.nextNodeID))
            GoToNode(currentNode.nextNodeID);
        else
            EndDialogue();
    }

    /// <param name="replay">True al volver a mostrar el mismo nodo (tras el texto de prueba incorrecta):
    /// no se repiten sus efectos (flags, eventos, entregar objetos ni registrar testimonios).</param>
    private void ShowNode(DialogueNode node, bool replay = false)
    {
        if (node == null)
        {
            Debug.LogError("[DialogueManager] Nodo NULL");
            return;
        }

        if (!TryGetDialogueUI(out IDialogueView dialogueUI))
            return;

        // Cada nodo muestra solo sus propias opciones. Sin esto, al llegar a un nodo por un camino
        // que no es una opcion (p. ej. presentar una prueba), se quedaban en pantalla las del nodo
        // anterior y bloqueaban el avance (la UI no deja avanzar mientras haya opciones visibles).
        dialogueUI.ClearChoices();
        showingWrongEvidenceFeedback = false;

        if (!replay)
            ApplyNodeEffects(node);
       
        // speakerID vacio = narracion (p. ej. "X added to the journal."): sin nombre ni retrato.
        bool hasSpeaker = !string.IsNullOrEmpty(node.speakerID);
        DialogueCharacter charData = hasSpeaker ? currentDialogue.GetCharacter(node.speakerID) : null;
        string speakerName = !hasSpeaker ? string.Empty : charData != null ? charData.displayName : "???";
        Sprite expressionSprite = charData?.GetExpression(node.expression);

        string text = node.text;
        if (node.giveItem != null && string.IsNullOrWhiteSpace(text))
            text = $"{node.giveItem.Name} added to the journal.";

        dialogueUI.ShowLine(charData, speakerName, text, expressionSprite);

        if (node.giveItem != null && !replay)
        {
            GiveItem(node.giveItem);
            dialogueUI.ShowReceivedItem(node.giveItem);
        }
        else
        {
            dialogueUI.HideReceivedItem();
        }

        if (!replay && ShouldRegisterImportantLine(node, charData))
        {
            onTestimonyRegistered?.Raise(new TestimonyEntry(charData.displayName, GetTestimonyPortrait(charData, expressionSprite), node.text, node.testimony));
        }

        var validChoices = GetValidChoices(node);
        if (validChoices.Count > 0)
            dialogueUI.ShowChoices(validChoices);

        TrySubscribeToEvidenceUI(dialogueUI);
        dialogueUI.SetEvidenceButtonVisible(node.allowsEvidencePresentation);
    }

    /// <summary>Retrato del diario: Portrait; si no hay, la expresión neutral; si no, la de esta línea.</summary>
    private static Sprite GetTestimonyPortrait(DialogueCharacter character, Sprite expressionSprite)
    {
        if (character.portrait != null)
            return character.portrait;
        if (character.neutral != null)
            return character.neutral;
        return expressionSprite;
    }

    /// <summary>
    /// Un personaje le da una prueba a Lyra: va al inventario (que se guarda con la partida)
    /// y, si es una pista con flag de descubrimiento, la marca como descubierta.
    /// Si ya la tenia (dialogo repetido), no se duplica.
    /// </summary>
    private void GiveItem(ItemSO item)
    {
        if (item is TestimonyItemSO)
        {
            Debug.LogWarning($"[DialogueManager] '{item.name}' es un testimonio: los testimonios se registran con el campo 'testimony' del nodo, no con giveItem.");
            return;
        }

        InventorySO inventory = InventoryRuntime.Instance != null ? InventoryRuntime.Instance.GetInventory() : null;
        if (inventory == null)
        {
            Debug.LogWarning($"[DialogueManager] No hay inventario: '{item.name}' no se ha entregado.");
            return;
        }

        if (!inventory.Contains(item))
        {
            int notAdded = inventory.AddItem(item, 1);
            if (notAdded > 0)
            {
                Debug.LogWarning($"[DialogueManager] Inventario lleno: '{item.name}' no se ha entregado. Sube Size en el InventorySO.");
                return;
            }

            UIGameEvents.RaiseEvidenceRegistered(item);
        }

        if (item is ClueItemSO clue && clue.DiscoveryFlag != null && GameProgress.Instance != null)
            GameProgress.Instance.AddFlag(clue.DiscoveryFlag);
    }

    private bool ShouldRegisterImportantLine(DialogueNode node, DialogueCharacter character)
    {
        if (node.testimony == null || character == null)
            return false;

        return PeopleJournalSystem.Instance == null || !PeopleJournalSystem.Instance.HasTestimony(node.testimony);
    }

    private void ApplyNodeEffects(DialogueNode node)
    {
        AddFlags(node.onEnterFlags, true);
        RaiseEvents(node.onEnterEvents);
    }

    public void ChooseChoice(DialogueChoice choice)
    {
        if (choice == null)
        {
            return;
        }

        AddFlags(choice.addFlags);

        if (choice.reputationChange != 0)
            ReputationManager.Instance?.AddReputation(choice.reputationChange);

        choice.onSelectedEvent?.Raise();

        if (choice.endsDialogue)
        {
            EndDialogue();
            return;
        }

        CurrentView?.ClearChoices();
        GoToNode(choice.nextNodeID);
    }

    public void EndDialogue()
    {
        MarkCurrentDialogueTopicAsSeen();

        SetDialogueActive(false);
        CurrentView?.Hide();

        // Solo se transforma si el dialogo que acaba es uno de transformacion del NPC (p. ej. Revelation).
        currentNPC?.TryTransform(currentDialogue);

        showingWrongEvidenceFeedback = false;
        runner = null;
        currentNode = null;
        currentDialogue = null;
        currentNPC = null;
        currentDialogueTopic = null;
    }

    private void SetDialogueActive(bool isActive)
    {
        onDialogueStateChannel?.Raise(isActive);

        if (player != null)
            player.canMove = !isActive;
    }

    /// <summary>
    /// Vista activa: la de UI Toolkit si está en la escena; si no, la uGUI de respaldo.
    /// Se comprueba con el tipo concreto para que funcione el null de Unity (objetos destruidos).
    /// </summary>
    private static IDialogueView CurrentView
    {
        get
        {
            if (UIT_DialogueUI.Instance != null)
                return UIT_DialogueUI.Instance;
            if (DialogueUI.Instance != null)
                return DialogueUI.Instance;
            return null;
        }
    }

    private bool TryGetDialogueUI(out IDialogueView dialogueUI)
    {
        dialogueUI = CurrentView;
        if (dialogueUI != null)
            return true;

        // Diagnóstico: ¿existe pero está desactivada (y por eso nunca hizo Awake)?
        var inactiveView = FindFirstObjectByType<UIT_DialogueUI>(FindObjectsInactive.Include);
        if (inactiveView != null)
            Debug.LogError($"[DialogueManager] '{inactiveView.name}' tiene UIT_DialogueUI pero está desactivado " +
                           "(el GameObject, un padre o el componente). Actívalo en la escena.", inactiveView);
        else
            Debug.LogError("[DialogueManager] No hay vista de diálogo en la escena (UIT_DialogueUI ni DialogueUI).");

        // Sin vista no hay forma de avanzar: se libera al jugador en vez de dejarlo bloqueado.
        SetDialogueActive(false);
        return false;
    }

    private List<DialogueChoice> GetValidChoices(DialogueNode node)
    {
        List<DialogueChoice> validChoices = new();

        if (node.choices == null || node.choices.Count == 0)
            return validChoices;

        foreach (DialogueChoice choice in node.choices)
        {
            if (choice == null)
                continue;

            bool hasFlags =
                GameProgress.Instance == null ||
                GameProgress.Instance.HasAllFlags(choice.requiredFlags);

            bool hasReputation =
                ReputationManager.Instance == null ||
                ReputationManager.Instance.HasReputation(choice.requiredReputation);

            if (hasFlags && hasReputation)
                validChoices.Add(choice);
        }

        return validChoices;
    }

    public void ShowDialogueSelector(List<DialogueCondition> topics, NPC npc)
    {
        if (topics == null || topics.Count == 0)
            return;

        currentNPC = npc;
        SetDialogueActive(true);

        if (!TryGetDialogueUI(out IDialogueView dialogueUI))
            return;

        dialogueUI.ShowDialogueSelector(npc != null ? npc.DisplayName : null, topics, HasSeenDialogueTopic, SelectDialogueTopic);
    }

    private void SelectDialogueTopic(DialogueCondition topic)
    {
        if (topic?.dialogue == null)
            return;

        CurrentView?.ClearChoices();
        StartDialogue(topic.dialogue, currentNPC, topic);
    }

    // ---------------- SAVE / LOAD ----------------

    /// <summary>Temas de conversacion ya hablados (claves caso|npc|tema), para el SaveSystem.</summary>
    public List<string> GetSeenDialogueTopics()
    {
        return new List<string>(seenDialogueTopicKeys);
    }

    /// <summary>Sustituye los temas vistos por los de la partida cargada. null = partida nueva.</summary>
    public void RestoreSeenDialogueTopics(IEnumerable<string> keys)
    {
        seenDialogueTopicKeys.Clear();

        if (keys == null)
            return;

        foreach (string key in keys)
        {
            if (!string.IsNullOrEmpty(key))
                seenDialogueTopicKeys.Add(key);
        }
    }

    private bool HasSeenDialogueTopic(DialogueCondition topic)
    {
        string key = GetDialogueTopicKey(topic);
        return !string.IsNullOrEmpty(key) && seenDialogueTopicKeys.Contains(key);
    }

    private void MarkCurrentDialogueTopicAsSeen()
    {
        string key = GetDialogueTopicKey(currentDialogueTopic);
        if (!string.IsNullOrEmpty(key))
            seenDialogueTopicKeys.Add(key);
    }

    private string GetDialogueTopicKey(DialogueCondition topic)
    {
        string caseId = GetCurrentCaseId();
        string npcId = currentNPC != null ? currentNPC.DialogueId : "global";

        if (topic == null)
        {
            string dialogueId = currentDialogue != null ? currentDialogue.name : string.Empty;
            return string.IsNullOrEmpty(dialogueId) ? string.Empty : $"{caseId}|{npcId}|{dialogueId}";
        }

        string topicId = !string.IsNullOrWhiteSpace(topic.topicId)
            ? topic.topicId.Trim()
            : topic.dialogue != null ? topic.dialogue.name : string.Empty;

        return string.IsNullOrEmpty(topicId) ? string.Empty : $"{caseId}|{npcId}|{topicId}";
    }

    private string GetCurrentCaseId()
    {
        CaseData currentCaseData = CaseManager.Instance != null ? CaseManager.Instance.GetCurrentCaseData() : null;

        if (currentCaseData == null)
            return "global";

        return !string.IsNullOrWhiteSpace(currentCaseData.caseID)
            ? currentCaseData.caseID.Trim()
            : currentCaseData.name;
    }

    private void AddFlags(List<FlagSO> flags, bool logAddedFlags = false)
    {
        if (flags == null || GameProgress.Instance == null)
            return;

        foreach (FlagSO flag in flags)
        {
            if (flag == null)
                continue;

            if (logAddedFlags)
                Debug.Log($"[Dialogue] Adding flag: {flag.id}");

            GameProgress.Instance.AddFlag(flag);
        }
    }

    private void RaiseEvents(List<GameEventSO> events)
    {
        if (events == null)
            return;

        foreach (GameEventSO evt in events)
            evt?.Raise();
    }

    // ---------------- EVIDENCE PRESENTATION ----------------

    private void TrySubscribeToEvidenceUI(IDialogueView view)
    {
        if (view == null || ReferenceEquals(view, subscribedView))
            return;

        // Al cambiar de escena la vista anterior se destruye: se suelta y se engancha la nueva.
        UnsubscribeFromEvidenceUI();

        view.OnEvidenceItemSelected += HandlePresentedItem;
        subscribedView = view;
    }

    private void UnsubscribeFromEvidenceUI()
    {
        if (subscribedView == null)
            return;

        subscribedView.OnEvidenceItemSelected -= HandlePresentedItem;
        subscribedView = null;
    }

    public void OpenEvidencePicker()
    {
        if (currentNode == null || !currentNode.allowsEvidencePresentation)
            return;

        CurrentView?.OpenEvidencePicker();
    }

    private void HandlePresentedItem(ItemSO item)
    {
        if (currentNode == null || !currentNode.allowsEvidencePresentation)
            return;

        DialogueEvidenceOption match = currentNode.evidenceOptions?.Find(o => o.item == item);
        Debug.Log($"[Present] Nodo '{currentNode.id}' recibe '{(item != null ? item.name : "null")}': {(match != null ? "CORRECTO -> " + match.nextNodeID : "no coincide")}");

        if (match != null)
        {
            AddFlags(match.addFlags, true);
            match.onSelectedEvent?.Raise();
            CurrentView?.SetEvidenceButtonVisible(false);
            GoToNode(match.nextNodeID);
            return;
        }

        // Con nodo de respuesta propio, la reaccion la da ese nodo.
        if (!string.IsNullOrEmpty(currentNode.wrongEvidenceNodeID))
        {
            CurrentView?.SetEvidenceButtonVisible(false);
            GoToNode(currentNode.wrongEvidenceNodeID);
            return;
        }

        ShowWrongEvidenceFeedback();
    }

    /// <summary>
    /// Muestra wrongEvidenceFeedback como narracion en el cuadro de dialogo (sin nombre ni retrato).
    /// Al continuar, Next() vuelve a mostrar el nodo actual.
    /// </summary>
    private void ShowWrongEvidenceFeedback()
    {
        if (string.IsNullOrWhiteSpace(currentNode.wrongEvidenceFeedback))
            return;

        if (!TryGetDialogueUI(out IDialogueView dialogueUI))
            return;

        dialogueUI.ClearChoices();
        dialogueUI.HideReceivedItem();
        dialogueUI.SetEvidenceButtonVisible(false);
        dialogueUI.ShowLine(null, string.Empty, currentNode.wrongEvidenceFeedback, null);
        showingWrongEvidenceFeedback = true;
    }

    protected override void OnDestroy()
    {
        UnsubscribeFromEvidenceUI();

        base.OnDestroy();
    }
}