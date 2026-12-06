using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    private PlayerController_Actions player;

    [SerializeField] private Transform minLimit;
    [SerializeField] private Transform maxLimit;

    private float halfHeight;
    private float halfWidth;

    void Start()
    {
        Camera cam = Camera.main;
        halfHeight = cam.orthographicSize;
        halfWidth = halfHeight * cam.aspect;

        // Red de seguridad: si Lyra lanzo OnPlayerSpawned (en su Awake) antes de que esta camara
        // se suscribiera (en su OnEnable), el aviso se pierde y la camara no la sigue.
        // Unity no garantiza ese orden entre objetos; en Start ya existen todos los de la escena.
        if (player == null)
            player = FindFirstObjectByType<PlayerController_Actions>();
    }

    void OnEnable()
    {
        PlayerController_Actions.OnPlayerSpawned += SetPlayer;
    }

    void OnDisable()
    {
        PlayerController_Actions.OnPlayerSpawned -= SetPlayer;

    }

    void SetPlayer(PlayerController_Actions p)
    {
        player = p;
    }

    void LateUpdate()
    {
        if (player == null) return;

        Vector3 pos = player.transform.position;

        float x = Mathf.Clamp(pos.x, minLimit.position.x + halfWidth, maxLimit.position.x - halfWidth);
        float y = Mathf.Clamp(pos.y, minLimit.position.y + halfHeight, maxLimit.position.y - halfHeight);

        transform.position = new Vector3(x, y, transform.position.z);
    }
}