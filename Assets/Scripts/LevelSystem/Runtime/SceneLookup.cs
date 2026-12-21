using UnityEngine;

namespace LegoPuzzle.Runtime
{
    /// <summary>
    /// Cached scene lookups so gameplay code does not call FindAnyObjectByType on every click.
    /// </summary>
    public static class SceneLookup
    {
        private static Canvas cachedCanvas;

        public static Canvas FindCanvas()
        {
            if (cachedCanvas != null) return cachedCanvas;
            cachedCanvas = Object.FindAnyObjectByType<Canvas>();
            return cachedCanvas;
        }

        public static T Find<T>(bool includeInactive = false) where T : Object
        {
            return Object.FindAnyObjectByType<T>(
                includeInactive ? FindObjectsInactive.Include : FindObjectsInactive.Exclude);
        }

        public static void ClearCache()
        {
            cachedCanvas = null;
        }
    }
}
