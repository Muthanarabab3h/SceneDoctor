using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace MuthanaRebabah.SceneDoctor.Tests
{
    public class DemoSceneTests
    {
        private const string Source =
            "Packages/com.muthanarebabah.scenedoctor/Samples~/DemoScene/SceneDoctorDemo.unity";

        private string copy;

        [SetUp]
        public void SetUp()
        {
            // Unity does not import Samples~, so the test opens a temporary copy.
            copy = AssetDatabase.GenerateUniqueAssetPath("Assets/SceneDoctorDemoTest.unity");
            File.Copy(Path.GetFullPath(Source), copy);
            AssetDatabase.ImportAsset(copy);
            EditorSceneManager.OpenScene(copy, OpenSceneMode.Single);
        }

        [TearDown]
        public void TearDown()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AssetDatabase.DeleteAsset(copy);
        }

        [Test]
        public void EveryIssueType_IsFoundExactlyOnce()
        {
            var found = SceneScanner.ScanOpenScenes(new ScanSettings()).Select(i => $"{i.Type}: {i.ObjectPath}");

            Assert.That(found, Is.EquivalentTo(new[]
            {
                "MissingScript: Missing Script",
                "MissingMaterial: Missing Material",
                "MissingMesh: Missing Mesh",
                "FloatingObject: Floating Object",
                "BuriedObject: Buried Object",
                "DuplicateCollider: Duplicate Collider",
                "OverlappingColliders: Overlapping Colliders",
                "InvisibleWall: Invisible Wall",
                "BelowWorld: Below World"
            }));
        }

        [Test]
        public void MissingScript_IsRemovedWithUndo()
        {
            var issue = SceneScanner.ScanOpenScenes(new ScanSettings()).Single(i => i.Type == IssueType.MissingScript);

            Assert.That(IssueFixer.Fix(issue), Is.True);
            Assert.That(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(issue.Target), Is.Zero);

            Undo.PerformUndo();
            Assert.That(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(issue.Target), Is.EqualTo(1));

            Undo.PerformRedo();
            Assert.That(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(issue.Target), Is.Zero);
        }
    }
}
