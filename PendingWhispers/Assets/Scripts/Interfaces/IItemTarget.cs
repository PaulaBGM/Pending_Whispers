namespace Inventory
{
    /// <summary>
    /// Marca un IInteractable que acepta el objeto que Lyra lleva en la mano.
    ///
    /// Con un objeto en la mano, el jugador ignora los clics sobre interactuables que
    /// NO implementan esta interfaz (pistas, NPCs...). Si algún día un NPC debe aceptar
    /// objetos, basta con que NPC implemente IItemTarget y lea HeldItemState.Current en Interact.
    /// </summary>
    public interface IItemTarget
    {
    }
}