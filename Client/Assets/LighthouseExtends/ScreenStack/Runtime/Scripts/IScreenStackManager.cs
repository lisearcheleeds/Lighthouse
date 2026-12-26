using System;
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

        // Reopens the stack saved under the scene history entry being entered, on top of what is open. Opens nothing when no save exists.
        UniTask Resume(SceneHistoryEntryId historyEntryId, bool isPlayInAnimation);

        // Calls the action right before the next command, so that the commands of the action come first.
        // An action that has not been called yet is replaced. Without an implementation the action is never called.
        void RunBeforeNextCommand(Action action)
        {
        }
    }
}