// What the packet classes and the update manager compiled here without the game name
namespace UnityEngine {
    public struct Vector2(float x, float y) {
        public float x = x, y = y;
    }

    public struct Vector3(float x, float y, float z) {
        public float x = x, y = y, z = z;
    }
}

namespace SSMP.Game.Client.Entity.Component {
    internal enum EntityComponentType : ushort { None }
}

namespace SSMP.Networking {
    internal static class ConnectionManager {
        public const int AckSize = 64;
    }
}
