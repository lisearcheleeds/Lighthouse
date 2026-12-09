using System;
using System.Collections.Generic;
using System.Linq;
using LighthouseExtends.ScreenWindow;
using NUnit.Framework;
using UnityEngine;

namespace LighthouseExtends.ScreenWindow.Tests.EditMode
{
    /// <summary>
    /// Type contracts over every loaded assembly:
    /// IScreenWindowState implementations are concrete [Serializable] classes resolvable by type name,
    /// and IScreenWindowData key groups (for data with a parameterless constructor) are unique.
    /// </summary>
    public class ScreenWindowContractTest
    {
        [Test]
        public void EveryScreenWindowStateIsSerializableAndRoundTrips()
        {
            var stateTypes = FindConcreteImplementations(typeof(IScreenWindowState));
            Assert.That(0 < stateTypes.Count, Is.True, "The dummy state below must be found so this check stays alive.");

            foreach (var stateType in stateTypes)
            {
                Assert.That(
                    stateType.IsDefined(typeof(SerializableAttribute), false),
                    Is.True,
                    $"{stateType.Name} must have [Serializable]. JsonUtility silently writes an empty object otherwise.");
                Assert.That(stateType.IsAbstract, Is.False, $"{stateType.Name} must be concrete.");
                Assert.That(
                    Type.GetType(stateType.AssemblyQualifiedName),
                    Is.EqualTo(stateType),
                    $"{stateType.Name} must be resolvable from its assembly qualified name.");

                var instance = Activator.CreateInstance(stateType, true);
                var restored = JsonUtility.FromJson(JsonUtility.ToJson(instance), stateType);
                Assert.That(restored, Is.Not.Null, $"{stateType.Name} must round-trip through JsonUtility.");
            }
        }

        [Test]
        public void ScreenWindowDataKeyGroupsAreUnique()
        {
            var ownerByGroup = new Dictionary<string, string>();
            foreach (var dataType in FindConcreteImplementations(typeof(IScreenWindowData)))
            {
                // Data that needs constructor arguments is expected to use ScreenWindowKey.FromType (type names are unique).
                var constructor = dataType.GetConstructor(Type.EmptyTypes);
                if (constructor == null)
                {
                    continue;
                }

                var group = ((IScreenWindowData)constructor.Invoke(null)).Key.Group;
                if (ownerByGroup.TryGetValue(group, out var owner))
                {
                    Assert.Fail($"ScreenWindowKey.Group '{group}' is used by both {owner} and {dataType.Name}.");
                }

                ownerByGroup[group] = dataType.Name;
            }
        }

        static IReadOnlyList<Type> FindConcreteImplementations(Type interfaceType)
        {
            var results = new List<Type>();
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try
                {
                    types = assembly.GetTypes();
                }
                catch (System.Reflection.ReflectionTypeLoadException exception)
                {
                    types = exception.Types.Where(t => t != null).ToArray();
                }

                results.AddRange(types.Where(t => !t.IsInterface && interfaceType.IsAssignableFrom(t)));
            }

            return results;
        }

        [Serializable]
        sealed class DummyScreenWindowState : IScreenWindowState
        {
            public int dummyValue;
        }
    }
}
