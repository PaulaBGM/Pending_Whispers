using UnityEngine;
using System.Collections;

public class DuRhum_DrinkAnim : MonoBehaviour
{
    private Animator anim;

    [SerializeField] private float minDrinkInterval = 5f;
    [SerializeField] private float maxDrinkInterval = 20f;
    [SerializeField] private float drinkDuration = 2f;

    void Start()
    {
        anim = GetComponent<Animator>();
        StartCoroutine(DrinkRoutine());
    }

    IEnumerator DrinkRoutine()
    {
        while (true)
        {
            // Espera un tiempo aleatorio
            float randomTime = Random.Range(minDrinkInterval, maxDrinkInterval);
            yield return new WaitForSeconds(randomTime);

            // Activa la animación
            anim.SetBool("Drink", true);

            yield return new WaitForSeconds(drinkDuration);

            // Desactiva la animación
            anim.SetBool("Drink", false);
        }
    }
}