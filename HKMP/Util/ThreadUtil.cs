using Hkmp.Networking.Client.Connection;
using UnityEngine;

namespace Hkmp.Util;

/// <summary>
/// Drives the main thread mailbox from Unity's frame loop.
/// </summary>
internal class ThreadUtil : MonoBehaviour {
    /// <summary>
    /// Instantiate this static class.
    /// </summary>
    public static void Instantiate() {
        var threadUtilObject = new GameObject();
        threadUtilObject.AddComponent<ThreadUtil>();
        DontDestroyOnLoad(threadUtilObject);
    }

    public void Update() {
        MainThreadMailbox.Shared.Drain();
    }
}
