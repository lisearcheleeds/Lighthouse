using System;
using System.Collections.Generic;
using System.Linq;

namespace Lighthouse.Scene
{
    /// <summary>
    /// Represents a group of one or more main scenes paired with their associated module scenes.
    /// Provides a SceneModuleMap dictionary for fast lookup of module scenes by main scene.
    /// A main scene without module scenes may be given with null instead of an empty array.
    /// </summary>
    public sealed class SceneGroup
    {
        public MainSceneId[] MainSceneIds { get; }
        public ModuleSceneId[] SceneModuleIds { get; }

        public IReadOnlyDictionary<MainSceneId, ModuleSceneId[]> SceneModuleMap { get; }

        public SceneGroup(Dictionary<MainSceneId, ModuleSceneId[]> sceneModuleMap)
        {
            SceneModuleMap = sceneModuleMap.ToDictionary(x => x.Key, x => x.Value ?? Array.Empty<ModuleSceneId>());

            MainSceneIds = SceneModuleMap.Keys
                .Distinct()
                .ToArray();

            SceneModuleIds =
                SceneModuleMap.Values.SelectMany(x => x)
                .Distinct()
                .ToArray();
        }
    }
}