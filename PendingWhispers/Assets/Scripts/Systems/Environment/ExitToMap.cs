using UnityEngine;

public class ExitToMap : MonoBehaviour
{
    private void OnTriggerEnter2D(Collider2D other)
    {
        Debug.Log("Trigger 2D detectado");

        if (other.CompareTag("Player"))
        {
            Debug.Log("Player detectado");
            SceneController.Instance.LoadScene("SC_ParisMap");
        }
    }
}