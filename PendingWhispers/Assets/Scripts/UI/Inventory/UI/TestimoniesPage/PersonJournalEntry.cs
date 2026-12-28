using System.Collections.Generic;
using UnityEngine;
using Inventory.Model;

[System.Serializable]
public class PersonJournalEntry : IJournalEntry
{
    public string id;

    public string personName;

    public Sprite portrait;

    public string shortDialogue;

    public string fullDialogue;

    public List<string> dialogues;

    public List<TestimonyItemSO> testimonies;

    // Texto de perfil (opcional). Lo pone PeopleJournalSystem cuando el personaje se desbloquea por flag.
    public string profileText;

    public Sprite Icon => portrait;

    public string Title => personName;

    public string Description => fullDialogue;
}