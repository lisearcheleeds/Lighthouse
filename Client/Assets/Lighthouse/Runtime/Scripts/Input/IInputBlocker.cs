using System;

namespace Lighthouse.Input
{
    /// <summary>
    /// Blocks the input of the whole screen, for example during scene transitions.
    /// The product registers an implementation. LHInputBlocker of LighthouseExtends.UIComponent can be used as it is.
    /// </summary>
    public interface IInputBlocker
    {
        /// <summary>
        /// Holds a block for the owner type T until it is released. Blocks are counted, so every one of them has to be released.
        /// Release it with either Dispose of the returned handle or UnBlock. Doing both releases it only once.
        /// </summary>
        IDisposable Block<T>(bool isSystemLayer = false);

        /// <summary>
        /// Releases the newest block that is still held for the owner type T on the given layer. Does nothing when there is none.
        /// </summary>
        void UnBlock<T>(bool isSystemLayer = false);

        /// <summary>
        /// True while at least one block is held. For input that a cover over the screen does not stop, like keys.
        /// An implementation that leaves this out does not stop them.
        /// </summary>
        bool IsBlocked => false;
    }
}
