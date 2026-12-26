using UnityEngine;

namespace MiniJam.Combat
{
    public interface IImmobilizable
    {
        bool IsImmobilized { get; }
        void ApplyImmobilize(float duration, GameObject source);
    }
}
