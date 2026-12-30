namespace Lighthouse.Scene
{
    /// <summary>
    /// The TransitionData of the OnLeave calls in a reboot. There is no next scene, so MainSceneId is null.
    /// </summary>
    sealed class RebootTransitionData : TransitionDataBase
    {
        public override MainSceneId MainSceneId => null;
    }
}
