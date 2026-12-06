using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class InputController : BaseSingleton<InputController>
{
    public event Action OnPausePressed;
    public event Action OnSubmitPressed;
    public event Action OnClickPressed;
    public event Action OnMapPressed;
    public event Action OnInventoryPressed;
    public event Action OnDetectionPressed;

    private PlayerInput playerInput;

    private InputAction pauseAction;
    private InputAction submitAction;
    private InputAction clickAction;
    private InputAction mapAction;
    private InputAction inventoryAction;
    private InputAction detectionAction;

    // Asset de acciones en uso (Project-wide Actions): se vigila entero, no solo las acciones de arriba.
    private InputActionAsset actionsAsset;

    protected override void Awake()
    {
        base.Awake();
        if (Instance != this) return; // nuevo
        playerInput = GetComponent<PlayerInput>();
    }

    private void OnEnable()
    {
        // Copia de otra escena que se va a destruir: no se engancha a nada.
        if (Instance != this)
            return;

        // Se usan las acciones del proyecto (Project-wide Actions = InputSystem_Actions), que
        // Unity activa al arrancar y no dependen de ningun PlayerInput. Antes se leian de
        // playerInput.actions: al venir de otra escena con PlayerInput (HUB -> mapa -> casa),
        // el PlayerInput nuevo podia hacer una COPIA del asset que nunca se activaba y se
        // quedaba sin teclado/raton, asi que el clic no llegaba y el jugador no se movia.
        InputActionAsset actions = InputSystem.actions;
        if (actions == null && playerInput != null)
            actions = playerInput.actions;

        if (actions == null)
        {
            Debug.LogError("[InputController] No hay acciones de input (Project-wide Actions ni PlayerInput).", this);
            return;
        }

        actionsAsset = actions;

        pauseAction = actions["PauseMenu"];
        submitAction = actions["Submit"];
        clickAction = actions["Click"];
        mapAction = actions["Map"];
        inventoryAction = actions["Inventory"];
        detectionAction = actions["Detection"];

        // Por si algo las desactivo (no hace nada si ya estan activas).
        pauseAction.Enable();
        submitAction.Enable();
        clickAction.Enable();
        mapAction.Enable();
        inventoryAction.Enable();
        detectionAction.Enable();

        pauseAction.performed += OnPause;
        submitAction.performed += OnSubmit;
        clickAction.performed += OnClick;
        mapAction.performed += OnMap;
        inventoryAction.performed += OnInventory;
        detectionAction.performed += OnDetection;
    }

    private void OnDisable()
    {
        if (clickAction == null)
            return;

        pauseAction.performed -= OnPause;
        submitAction.performed -= OnSubmit;
        clickAction.performed -= OnClick;
        mapAction.performed -= OnMap;
        inventoryAction.performed -= OnInventory;
        detectionAction.performed -= OnDetection;
    }

    // Cada escena trae un PlayerInput que usa este mismo asset de acciones (InputSystem_Actions).
    // Al cambiar de escena, el PlayerInput de la escena que se va se destruye y DESACTIVA TODO el
    // asset: el mapa Player (clic para andar) y tambien el mapa UI (Point/Click de los botones de
    // UI Toolkit, como el del diario, y la accion que escucha UIT_JournalController).
    // Si lo hace despues de nuestro OnEnable, se queda apagado (pasaba al volver del sotano a la casa).
    // Por eso se comprueba cada frame que todas las acciones del asset sigan activas.
    private void Update()
    {
        if (Instance != this || actionsAsset == null)
            return;

        foreach (InputAction action in actionsAsset)
        {
            if (!action.enabled)
                action.Enable();
        }
    }

    private void OnPause(InputAction.CallbackContext ctx) => OnPausePressed?.Invoke();
   
    private void OnSubmit(InputAction.CallbackContext ctx) => OnSubmitPressed?.Invoke();
    private void OnClick(InputAction.CallbackContext ctx) => OnClickPressed?.Invoke();
    private void OnMap(InputAction.CallbackContext ctx) => OnMapPressed?.Invoke();
    private void OnInventory(InputAction.CallbackContext ctx) => OnInventoryPressed?.Invoke();
    private void OnDetection(InputAction.CallbackContext ctx) => OnDetectionPressed?.Invoke();
}