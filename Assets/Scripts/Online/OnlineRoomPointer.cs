using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CounterAttack.Online
{
    [Serializable]
    public sealed class OnlineRoomPointer
    {
        public bool visible;
        public float x, z;
        public float? screenX { get; set; }
        public float? screenY { get; set; }
        public int icon;
        public string hoveredToken;
        public int? goalX { get; set; }
        public int? goalZ { get; set; }
        public int? targetX { get; set; }
        public int? targetZ { get; set; }
        public long? targetRevision { get; set; }
        public bool? targetPathDangerous { get; set; }

        internal bool Valid() => icon is >= 0 and <= 2 && Finite(x) && Finite(z)
            && (screenX == null && screenY == null || screenX is >= 0 and <= 1 && screenY is >= 0 and <= 1)
            && (hoveredToken == null || OnlineProtocolIds.IsValid(hoveredToken))
            && (goalX == null && goalZ == null || goalX is >= -25 and <= 24 && goalZ is >= -19 and <= 18)
            && (targetX == null && targetZ == null && targetRevision == null && targetPathDangerous == null
                || targetX is >= -25 and <= 24 && targetZ is >= -19 and <= 18 && targetRevision is >= 0);
        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value) && Mathf.Abs(value) <= 100f;

        internal bool CaptureScreen(Vector2 screen, Vector2 size)
        {
            if (size.x <= 0 || size.y <= 0 || !new Rect(Vector2.zero, size).Contains(screen)) return false;
            screenX = screen.x / size.x;
            screenY = screen.y / size.y;
            return true;
        }

        internal Vector2? ScreenPoint(Vector2 size) => screenX is float u && screenY is float v
            ? new Vector2(u * size.x, v * size.y) : null;

        // Viewer publications carry only cursor geometry, never gameplay hover targets.
        internal object PublicGeometry() => new { visible, x, z, screenX, screenY, icon };

        internal static OnlineRoomPointer ReadPublic(JToken token)
        {
            if (token is not JObject value) return null;
            try
            {
                var pointer = value.ToObject<OnlineRoomPointer>();
                return pointer?.Valid() == true ? pointer : null;
            }
            catch (JsonException) { return null; }
        }
    }
}
