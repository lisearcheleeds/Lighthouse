using System;
using NUnit.Framework;
using UnityEngine;

namespace LighthouseExtends.Addressable.Tests
{
    // Covers the dispose checks only. Lookups against real Addressables content need an Addressables setup,
    // which this repository does not have.
    [TestFixture]
    public class AssetScopeExistsTests
    {
        [Test]
        public void ExistsAsync_DisposedScope_ThrowsObjectDisposedException()
        {
            var manager = new AssetManager();
            var scope = manager.CreateScope();
            scope.Dispose();

            Assert.Throws<ObjectDisposedException>(() => scope.ExistsAsync<Texture2D>("a").GetAwaiter().GetResult());
        }

        [Test]
        public void LoadIfExistsAsync_DisposedScope_ThrowsObjectDisposedException()
        {
            var manager = new AssetManager();
            var scope = manager.CreateScope();
            scope.Dispose();

            Assert.Throws<ObjectDisposedException>(() => scope.LoadIfExistsAsync<Texture2D>("a").GetAwaiter().GetResult());
        }

        [Test]
        public void ExistsAsync_DisposedManager_ThrowsObjectDisposedException()
        {
            var manager = new AssetManager();
            var scope = manager.CreateScope();
            manager.Dispose();

            Assert.Throws<ObjectDisposedException>(() => scope.ExistsAsync<Texture2D>("a").GetAwaiter().GetResult());
        }
    }
}
