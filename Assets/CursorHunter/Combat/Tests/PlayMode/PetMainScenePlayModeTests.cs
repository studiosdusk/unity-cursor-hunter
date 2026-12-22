using System.Collections;
using System.Linq;
using CursorHunter.App;
using CursorHunter.Contracts;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CursorHunter.Combat.Tests
{
    public sealed class PetMainScenePlayModeTests
    {
        private Scene _mainScene;

        [UnityTearDown]
        public IEnumerator CleanUp()
        {
            if (_mainScene.IsValid() && _mainScene.isLoaded)
                yield return SceneManager.UnloadSceneAsync(_mainScene);
        }

        [UnityTest]
        public IEnumerator MainAcceptsAnOlderSevenSkillSnapshotWithoutSpawningTheCompanion()
        {
#if UNITY_EDITOR
            _mainScene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/CursorHunter/App/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var combat = Object.FindFirstObjectByType<CombatRunController>();
            var all = Object.FindFirstObjectByType<HuntManager>().CaptureCombatBalanceSettings().Skills;
            Assert.That(all, Has.Count.EqualTo(6));
            var legacy = all.Select(skill => new SkillCombatSnapshot(skill.SkillId, true))
                .Append(new SkillCombatSnapshot(SkillStatUpgrade.LegacyPetId, true)).ToArray();
            Assert.That(combat.PrepareRun(new RunRequest("old-pet-unlock", 15f), new CombatSnapshot(10L, 1f, .2f, 1)), Is.True);
            Assert.That(combat.ConfigureSkills(legacy, true), Is.True);
            Assert.That(combat.CommitStart(), Is.True);
            yield return null;
            var companion = _mainScene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<PetSkillController>(true)).Single();
            Assert.That(companion.transform.parent, Is.Null);
            Assert.That(companion.gameObject.activeSelf, Is.False);
            Assert.That(companion.IsPetVisible, Is.False);
            Assert.That(_mainScene.GetRootGameObjects().Any(root => root.name.Contains("BabyDragon")), Is.False);
            Assert.That(combat.TryAbortRun(RunEndReason.UserExit, default, out _), Is.True);
#else
            Assert.Ignore("Requires the Editor PlayMode scene loader.");
            yield break;
#endif
        }
    }
}
