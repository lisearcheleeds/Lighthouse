using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Object = UnityEngine.Object;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.ResourceManagement.ResourceLocations;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.TestTools;

namespace LighthouseExtends.Addressable.Tests.PlayMode
{
    /// <summary>
    /// Registers assets in Addressables that are loaded when the test says so. No Addressables content is needed.
    /// </summary>
    public abstract class AssetTestBase
    {
        sealed class TestProvider : ResourceProviderBase
        {
            public List<ProvideHandle> RunningLoads { get; } = new();
            public List<object> ReleasedAssets { get; } = new();
            public int LoadCount { get; private set; }

            public TestProvider()
            {
                m_ProviderId = Guid.NewGuid().ToString();
            }

            public override bool CanProvide(Type type, IResourceLocation location)
            {
                return true;
            }

            public override void Provide(ProvideHandle provideHandle)
            {
                LoadCount++;
                RunningLoads.Add(provideHandle);
            }

            public override void Release(IResourceLocation location, object asset)
            {
                ReleasedAssets.Add(asset);
            }
        }

        protected const string FailMessage = "The test lets this load fail.";

        readonly List<Object> assets = new();

        TestProvider provider;
        ResourceLocationMap locator;

        protected AssetManager Manager { get; private set; }
        protected IAssetScope Scope { get; private set; }

        // How often Addressables has started to load something. It loads an asset only once while the asset is used.
        protected int LoadCount => provider.LoadCount;

        protected IEnumerable<object> ReleasedAssets => provider.ReleasedAssets;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            // The first request starts Addressables. That logs errors, because this project has no content, but the assets of the test work.
            LogAssert.ignoreFailingMessages = true;
            var request = Addressables.LoadResourceLocationsAsync("nothing");
            while (!request.IsDone)
            {
                yield return null;
            }

            yield return null;
            Addressables.Release(request);
            LogAssert.ignoreFailingMessages = false;

            provider = new TestProvider();
            locator = new ResourceLocationMap(provider.ProviderId);
            Addressables.ResourceManager.ResourceProviders.Add(provider);
            Addressables.AddResourceLocator(locator);

            Manager = new AssetManager();
            Scope = Manager.CreateScope();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Scope.Dispose();
            Manager.Dispose();
            foreach (var load in provider.RunningLoads)
            {
                load.Complete(load.Location.Data, true, null);
            }

            yield return null;
            Addressables.RemoveResourceLocator(locator);
            Addressables.ResourceManager.ResourceProviders.Remove(provider);
            assets.ForEach(Object.Destroy);
            assets.Clear();
        }

        protected Texture2D RegisterTexture(string address, string label = null)
        {
            return Register(address, label, new Texture2D(1, 1) { name = address });
        }

        protected Sprite RegisterSprite(string address, string label = null)
        {
            return Register(address, label, Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero));
        }

        T Register<T>(string address, string label, T asset) where T : Object
        {
            assets.Add(asset);
            var location = new ResourceLocationBase(address, $"{address} ({typeof(T).Name})", provider.ProviderId, typeof(T)) { Data = asset };
            locator.Add(address, location);
            if (label != null)
            {
                locator.Add(label, location);
            }

            return asset;
        }

        // Ends the load of the asset.
        protected void Complete(Object asset)
        {
            TakeLoad(asset).Complete<object>(asset, true, null);
        }

        protected void Fail(Object asset, Exception exception = null)
        {
            // Addressables logs the exception.
            LogAssert.ignoreFailingMessages = true;
            TakeLoad(asset).Complete<object>(null, false, exception ?? new Exception(FailMessage));
        }

        ProvideHandle TakeLoad(Object asset)
        {
            var index = provider.RunningLoads.FindIndex(load => ReferenceEquals(load.Location.Data, asset));
            Assert.That(index, Is.Not.Negative, $"{asset.name} is not loading.");
            var load = provider.RunningLoads[index];
            provider.RunningLoads.RemoveAt(index);
            return load;
        }

        // Returns null when the task ends without an exception.
        protected static async UniTask<Exception> GetException(UniTask task)
        {
            try
            {
                await task.Timeout(TimeSpan.FromSeconds(5), DelayType.Realtime);
                return null;
            }
            catch (Exception exception)
            {
                return exception;
            }
        }
    }
}
