using Cysharp.Threading.Tasks;
using Lighthouse.Scene;

namespace LighthouseExtends.ScreenStack
{
    public interface IScreenStackManager
    {
        void Setup();

        UniTask Enqueue(IScreenStackData screenStackData);
        UniTask Open();
        UniTask Open(IScreenStackData screenStackData);

        UniTask Close();
        UniTask Close(IScreenStackData screenStackData);

        UniTask ClearAll();
        UniTask ClearCurrentAll();

        // Saves the open stack under the scene history entry being left, and closes it.
        UniTask Suspend(SceneHistoryEntryId historyEntryId);

        // Reopens the stack saved under the scene history entry being entered. Does nothing when no save exists.
        UniTask Resume(SceneHistoryEntryId historyEntryId, bool isPlayInAnimation);
    }
}