using System;
using System.Linq;
using System.Text.RegularExpressions;
using Lighthouse.Scene;
using Lighthouse.Scene.SceneTransitionPhase;
using Lighthouse.Scene.SceneTransitionStep;
using NUnit.Framework;
using VContainer;

namespace Lighthouse.Tests.EditMode
{
    /// <summary>
    /// With a Managed Stripping Level above Minimal, a player can lack constructors that only the container calls. The app cannot start then.
    /// </summary>
    public class CodeStrippingTest
    {
        [Test]
        public void ConstructorsForTheContainer_AreKept()
        {
            var classes = AppDomain.CurrentDomain.GetAssemblies()
                .Where(x => Regex.IsMatch(x.GetName().Name, @"^Lighthouse(Extends\.\w+)?\.Runtime$"))
                .SelectMany(x => x.GetTypes())
                .Where(x => x.IsPublic && x.IsClass && !x.IsAbstract && !typeof(UnityEngine.Object).IsAssignableFrom(x))
                .Where(x => x.GetInterfaces().Any(i => i.Assembly == x.Assembly))
                // The sequences create them with new.
                .Where(x => !typeof(ISceneTransitionPhase).IsAssignableFrom(x) && !typeof(ISceneTransitionStep).IsAssignableFrom(x))
                .ToArray();

            CollectionAssert.Contains(classes, typeof(MainSceneManager));
            CollectionAssert.IsEmpty(classes.Where(x => x.GetConstructor(Type.EmptyTypes) != null && !IsConstructorKept(x)), "These classes need a constructor with [Inject].");
        }

        static bool IsConstructorKept(Type type)
        {
            // [Preserve] on the class keeps its default constructor. It is for the packages without a reference to VContainer.
            return type.GetConstructors().Any(x => x.IsDefined(typeof(InjectAttribute), false))
                || type.IsDefined(typeof(UnityEngine.Scripting.PreserveAttribute), false);
        }
    }
}
