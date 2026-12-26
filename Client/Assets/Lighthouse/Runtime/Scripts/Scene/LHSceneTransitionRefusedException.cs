using System;

namespace Lighthouse.Scene
{
    /// <summary>
    /// Thrown by ISceneManager.TransitionScene and BackScene when the request cannot be accepted: during another transition or a reboot,
    /// to the scene that is on screen already, or with a backMainSceneId that is not in the history.
    /// Nothing has changed then, and the scene on screen goes on. There is no reason to reboot.
    /// </summary>
    public sealed class LHSceneTransitionRefusedException : InvalidOperationException
    {
        public LHSceneTransitionRefusedException(string message) : base(message)
        {
        }
    }
}
