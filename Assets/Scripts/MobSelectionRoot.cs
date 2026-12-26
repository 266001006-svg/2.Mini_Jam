using UnityEngine;

namespace MiniJam.World
{
    /// <summary>
    /// Ensures clicking any child SpriteRenderer (such as Visuals/Body) in Scene View
    /// selects the root mob GameObject instead of detaching its visual child.
    /// </summary>
    [SelectionBase]
    public class MobSelectionRoot : MonoBehaviour
    {
    }
}
