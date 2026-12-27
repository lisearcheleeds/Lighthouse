using System;
using NUnit.Framework;
using UnityEngine;

namespace LighthouseExtends.Addressable.Tests
{
    // Covers the dispose checks only. The lookups are covered by AssetScopeLoadTest in PlayMode.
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
