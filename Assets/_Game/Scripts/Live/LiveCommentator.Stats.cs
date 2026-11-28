using System;
using UnityEngine;

namespace Survivor
{
    /// <summary>
    /// The commentator's hook for the live's data recorder (LiveStats, Docs/ModeLive.md 22): kept in its own file so the
    /// commentator's code only has the one line that raises it (in Speak, when a line is picked to be said).
    /// </summary>
    public partial class LiveCommentator
    {
        /// <summary>A line starts being said: its kind ("cta", "thanks", "phase"...; null for free text) and its id (the ticker's words of a call to action, else its key).</summary>
        public static event Action<string, string> Spoke;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSpoke() => Spoke = null;

        static void RaiseSpoke(string kind, string id)
        {
            try { Spoke?.Invoke(kind, id); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }
}
