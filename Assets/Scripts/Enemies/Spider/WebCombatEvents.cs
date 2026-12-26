using System;
using UnityEngine;

namespace MiniJam.Enemies.Spider
{
    public static class WebCombatEvents
    {
        public static event Action<Transform, float> OnTargetWebbed;

        public static void RaiseTargetWebbed(Transform target, float duration)
        {
            if (target == null)
            {
                return;
            }

            OnTargetWebbed?.Invoke(target, duration);
        }
    }
}
