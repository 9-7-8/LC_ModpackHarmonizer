using Newtonsoft.Json;
using Unity.Collections;
using Unity.Netcode;

namespace ModpackHarmonizer
{
    /// <summary>The plumbing every part's Net uses: named Netcode messages that carry one JSON string. Each part keeps its own
    /// message names (all starting with <see cref="HarmonizerPlugin.NetPrefix"/>), handlers and error messages.</summary>
    internal static class JsonMessages
    {
        internal static CustomMessagingManager Manager => NetworkManager.Singleton?.CustomMessagingManager;

        /// <summary>Reads the JSON a message carries. Throws if it can't be read: a guest could send anything.</summary>
        internal static T Read<T>(FastBufferReader reader)
        {
            reader.ReadValueSafe(out string json);
            return JsonConvert.DeserializeObject<T>(json);
        }

        /// <summary>Sends <paramref name="what"/> as JSON, or nothing if there's no lobby. By default it can be large (up to
        /// 1 MB, in fragments); maxSize -1 means only the space it needs.</summary>
        internal static void Send(string name, object what, ulong to, NetworkDelivery delivery = NetworkDelivery.ReliableFragmentedSequenced, int maxSize = 1 << 20)
        {
            if (Manager == null) return;
            string json = JsonConvert.SerializeObject(what);
            using (var w = new FastBufferWriter(FastBufferWriter.GetWriteSize(json) + 16, Allocator.Temp, maxSize))
            {
                w.WriteValueSafe(json);
                Manager.SendNamedMessage(name, to, w, delivery);
            }
        }
    }
}
