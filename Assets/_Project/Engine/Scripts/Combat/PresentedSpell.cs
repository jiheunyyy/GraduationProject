using ArHunt.Core;

namespace ArHunt
{
    /// <summary>
    /// A spell with the effect it is cast with: what an attack spell asset becomes for a battle. The effect is a
    /// copy, so a battle keeps the one it began with.
    /// </summary>
    public sealed class PresentedSpell : AttackSpell
    {
        public SpellPresentation Presentation { get; }

        public PresentedSpell(
            string id,
            string name,
            int damage,
            SpellPresentation presentation,
            SpellAcquisition acquisition,
            int unlockLevel,
            string elementId,
            params HandSign[] sequence
        )
            : base(id, name, damage, acquisition, unlockLevel, elementId, sequence)
        {
            Presentation = presentation.Copy();
        }
    }
}
