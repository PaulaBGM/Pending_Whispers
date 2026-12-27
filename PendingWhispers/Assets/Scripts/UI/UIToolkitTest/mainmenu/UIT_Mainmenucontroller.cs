using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UIElements;

/// <summary>
/// Main menu controller for MainMenu_Template.uxml (UI Toolkit).
/// Start, Load and Exit are wired.
/// Keyboard/gamepad Submit is handled by UI Toolkit focus, so this class does not
/// subscribe to UIManager.OnSubmitPressed. That subscription started the game even
/// when another button had focus.
/// </summary>
[RequireComponent(typeof(UIDocument))]
public class UIT_MainMenuController : MonoBehaviour
{
    private const string StartButtonName = "BT_Start";
    private const string LoadButtonName = "BT_Load";
    private const string ExitButtonName = "BT_Exit";

    [Header("Flow")]
    [Tooltip("La partida nueva empieza en el despacho (HUB): el caso se acepta en la pizarra.")]
    [SerializeField] private string firstSceneName = "SC_Catacombs_HUB";

    [Header("New Game")]
    [Tooltip("Opcional. Vacío = no hay caso activo hasta aceptarlo en la pizarra del HUB.")]
    [SerializeField] private CaseData startingCase;

    [Header("Save")]
    [SerializeField] private int saveSlot = 0;

    // ---------------- PRUEBAS: EMPEZAR DESDE UN CAPÍTULO ----------------
    // Solo para probar. Al pulsar Start se añaden los flags del capítulo elegido
    // (como si los anteriores ya estuvieran jugados) y se carga su escena.
    // DESACTIVAR (useChapterStart = false) antes de entregar.
    [System.Serializable]
    private class ChapterStart
    {
        public string label = "Caso 2";
        [Tooltip("Flags que tendría el jugador al llegar a este punto (p. ej. EndCase1, MapUnlocked...).")]
        public List<FlagSO> flags = new();
        [Tooltip("Opcional. Caso que se carga como activo. Vacío = se acepta en la pizarra como siempre.")]
        public CaseData activeCase;
        [Tooltip("Opcional. Escena donde empezar. Vacío = la escena normal de partida nueva.")]
        public string sceneName;
    }

    [Header("Pruebas: empezar desde un capítulo")]
    [SerializeField] private bool useChapterStart;
    [Tooltip("Índice de la lista de abajo (0 = el primero).")]
    [SerializeField] private int chapterIndex;
    [SerializeField] private List<ChapterStart> chapterStarts = new();

    [Tooltip("Atajo para playtesting (también en builds): en el menú principal, mantener Shift y pulsar " +
             "1-9 empieza directamente en el capítulo de ese número de la lista (1 = el primero). " +
             "DESACTIVAR antes de publicar.")]
    [SerializeField] private bool chapterShortcuts = true;

    // Capítulo elegido con el atajo; -1 = ninguno (se usa useChapterStart/chapterIndex).
    private int shortcutChapter = -1;

    private UIDocument document;
    private Button startButton;
    private Button loadButton;
    private Button exitButton;
    private bool isLoading;

    private void Awake()
    {
        document = GetComponent<UIDocument>();
    }

    // UIDocument rebuilds its visual tree every time it is enabled,
    // so element references are queried here and not in Awake.
    private void OnEnable()
    {
        VisualElement root = document.rootVisualElement;

        startButton = root.Q<Button>(StartButtonName);
        loadButton = root.Q<Button>(LoadButtonName);
        exitButton = root.Q<Button>(ExitButtonName);

        if (startButton == null || exitButton == null)
        {
            Debug.LogError("[UIT_MainMenu] BT_Start or BT_Exit not found in UXML.", this);
            return;
        }

        if (loadButton == null)
            Debug.LogWarning($"[UIT_MainMenu] {LoadButtonName} not found in UXML. Load will be unavailable.", this);

        startButton.clicked += StartGame;
        exitButton.clicked += ExitGame;

        if (loadButton != null)
            loadButton.clicked += LoadGame;

        isLoading = false;
        SetButtonsEnabled(true);

        // Next frame: SaveSystem may not have run Awake yet when this OnEnable fires,
        // so the Load state is refreshed again here, then focus is given.
        startButton.schedule.Execute(() =>
        {
            RefreshLoadButton();
            startButton.Focus();
        });
    }

    private void OnDisable()
    {
        if (startButton != null)
            startButton.clicked -= StartGame;

        if (loadButton != null)
            loadButton.clicked -= LoadGame;

        if (exitButton != null)
            exitButton.clicked -= ExitGame;
    }

    // ---------------- PRUEBAS: ATAJO SHIFT + NÚMERO ----------------

    private void Update()
    {
        if (!chapterShortcuts || isLoading)
            return;

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || !keyboard.shiftKey.isPressed)
            return;

        KeyControl[] digits =
        {
            keyboard.digit1Key, keyboard.digit2Key, keyboard.digit3Key,
            keyboard.digit4Key, keyboard.digit5Key, keyboard.digit6Key,
            keyboard.digit7Key, keyboard.digit8Key, keyboard.digit9Key
        };
        KeyControl[] numpad =
        {
            keyboard.numpad1Key, keyboard.numpad2Key, keyboard.numpad3Key,
            keyboard.numpad4Key, keyboard.numpad5Key, keyboard.numpad6Key,
            keyboard.numpad7Key, keyboard.numpad8Key, keyboard.numpad9Key
        };

        for (int i = 0; i < digits.Length && i < chapterStarts.Count; i++)
        {
            if (digits[i].wasPressedThisFrame || numpad[i].wasPressedThisFrame)
            {
                shortcutChapter = i;
                StartGame();
                return;
            }
        }
    }

    // ---------------- NEW GAME ----------------

    public void StartGame()
    {
        if (isLoading)
            return;

        if (SceneController.Instance == null)
        {
            Debug.LogError("[UIT_MainMenu] SceneController not found in scene.", this);
            return;
        }

        isLoading = true;
        SetButtonsEnabled(false);

        // Persistent singletons keep the previous run's state (e.g. after Save and exit),
        // so it is cleared before starting a new game.
        if (SaveSystem.Instance != null)
            SaveSystem.Instance.ResetRuntimeState();

        // If CaseManager survived from a previous run, its Awake won't run again,
        // so the starting case is loaded here. If it doesn't exist yet, its own
        // Awake will load the case assigned in its inspector.
        ChapterStart chapter = GetChapterStart();

        if (chapter != null)
        {
            Debug.LogWarning($"[UIT_MainMenu] PRUEBA: empezando desde '{chapter.label}'. " +
                             "Desactiva 'Use Chapter Start' antes de entregar.", this);

            if (GameProgress.Instance != null)
                foreach (FlagSO flag in chapter.flags)
                    GameProgress.Instance.AddFlag(flag);

            if (CaseManager.Instance != null && chapter.activeCase != null)
                CaseManager.Instance.LoadCase(chapter.activeCase);

            SceneController.Instance.LoadScene(
                string.IsNullOrEmpty(chapter.sceneName) ? firstSceneName : chapter.sceneName);
            return;
        }

        if (CaseManager.Instance != null && startingCase != null)
            CaseManager.Instance.LoadCase(startingCase);

        SceneController.Instance.LoadScene(firstSceneName);
    }

    private ChapterStart GetChapterStart()
    {
        if (shortcutChapter >= 0 && shortcutChapter < chapterStarts.Count)
            return chapterStarts[shortcutChapter];

        if (!useChapterStart || chapterIndex < 0 || chapterIndex >= chapterStarts.Count)
            return null;

        return chapterStarts[chapterIndex];
    }

    // ---------------- LOAD ----------------

    public void LoadGame()
    {
        if (isLoading || SaveSystem.Instance == null)
            return;

        isLoading = true;
        SetButtonsEnabled(false);

        if (!SaveSystem.Instance.Load(saveSlot))
        {
            Debug.LogWarning("[UIT_MainMenu] Could not load the saved game.", this);
            isLoading = false;
            SetButtonsEnabled(true);
        }
    }

    private void RefreshLoadButton()
    {
        if (loadButton == null)
            return;

        bool hasSave = SaveSystem.Instance != null && SaveSystem.Instance.HasSave(saveSlot);
        loadButton.SetEnabled(hasSave && !isLoading);
    }

    // ---------------- EXIT ----------------

    public void ExitGame()
    {
        if (isLoading)
            return;

        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    // ---------------- HELPERS ----------------

    private void SetButtonsEnabled(bool enabled)
    {
        startButton?.SetEnabled(enabled);
        exitButton?.SetEnabled(enabled);

        // Load also depends on a save existing.
        RefreshLoadButton();
    }
}