using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MuthanaRebabah.SceneDoctor.Tests
{
    public class SceneScannerTests
    {
        private ScanSettings settings;

        [SetUp]
        public void SetUp()
        {
            settings = new ScanSettings();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = Vector3.one * 5f;
        }

        [TearDown]
        public void TearDown()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        private List<SceneIssue> Scan() => SceneScanner.ScanOpenScenes(settings);

        private static GameObject Cube(float x, float y, float z = 0f)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.position = new Vector3(x, y, z);
            return cube;
        }

        private SceneIssue ExpectSingle(IssueType type)
        {
            var issues = Scan();
            Assert.That(issues.Select(i => i.Type), Is.EqualTo(new[] { type }));
            return issues[0];
        }

        [Test]
        public void HealthyScene_HasNoIssues()
        {
            Cube(0f, 0.5f);
            Assert.That(Scan(), Is.Empty);
        }

        [Test]
        public void FloatingObject_IsReportedAndSnapsWithUndo()
        {
            var cube = Cube(0f, 2.5f);
            var issue = ExpectSingle(IssueType.FloatingObject);

            Assert.That(IssueFixer.Fix(issue), Is.True);
            Assert.That(cube.transform.position.y, Is.EqualTo(0.5f).Within(0.01f));
            Assert.That(Scan(), Is.Empty);

            Undo.PerformUndo();
            Assert.That(cube.transform.position.y, Is.EqualTo(2.5f).Within(0.001f));
        }

        [Test]
        public void GroundThreshold_IsRespected()
        {
            Cube(0f, 0.8f);
            ExpectSingle(IssueType.FloatingObject);

            settings.groundThreshold = 0.5f;
            Assert.That(Scan(), Is.Empty);
        }

        [Test]
        public void ObjectAttachedToWall_IsNotFloating()
        {
            Cube(0f, 2f).transform.localScale = new Vector3(4f, 4f, 0.2f);
            Cube(0f, 3f, 0.2f).transform.localScale = Vector3.one * 0.2f;

            Assert.That(Scan(), Is.Empty);
        }

        [Test]
        public void ChildOfRenderedParent_IsNotFloating()
        {
            var body = Cube(0f, 0.5f);
            Cube(0f, 3f).transform.SetParent(body.transform);

            Assert.That(Scan(), Is.Empty);
        }

        [Test]
        public void PartlyBuriedObject_IsReportedAndSnaps()
        {
            var cube = Cube(0f, 0.1f);
            IssueFixer.Fix(ExpectSingle(IssueType.BuriedObject));

            Assert.That(cube.transform.position.y, Is.EqualTo(0.5f).Within(0.01f));
        }

        [Test]
        public void FullyBuriedObject_IsReported()
        {
            Cube(0f, -1.2f);
            ExpectSingle(IssueType.BuriedObject);
        }

        [Test]
        public void ObjectUnderRoof_IsNotBuried()
        {
            Cube(0f, 0.5f);
            Cube(0f, 2.1f).transform.localScale = new Vector3(10f, 0.2f, 10f);
            Cube(4f, 1f).transform.localScale = new Vector3(0.2f, 2f, 10f);

            Assert.That(Scan(), Is.Empty);
        }

        [Test]
        public void DuplicateCollider_IsRemovedWithUndo()
        {
            var cube = Cube(0f, 0.5f);
            cube.AddComponent<BoxCollider>();

            IssueFixer.Fix(ExpectSingle(IssueType.DuplicateCollider));
            Assert.That(cube.GetComponents<BoxCollider>().Length, Is.EqualTo(1));

            Undo.PerformUndo();
            Assert.That(cube.GetComponents<BoxCollider>().Length, Is.EqualTo(2));
        }

        [Test]
        public void OverlappingColliders_AreReportedWithoutFix()
        {
            Cube(0f, 0.5f).AddComponent<SphereCollider>();
            Assert.That(IssueFixer.GetFixLabel(ExpectSingle(IssueType.OverlappingColliders)), Is.Null);
        }

        [Test]
        public void SolidColliderInsideTrigger_IsAccepted()
        {
            Cube(0f, 0.5f).AddComponent<SphereCollider>().isTrigger = true;
            Assert.That(Scan(), Is.Empty);
        }

        [Test]
        public void ColliderWithoutRenderer_IsInvisibleWall()
        {
            var wall = new GameObject("Wall", typeof(BoxCollider));
            wall.transform.position = new Vector3(0f, 1.5f, 0f);
            wall.transform.localScale = new Vector3(4f, 3f, 0.3f);

            ExpectSingle(IssueType.InvisibleWall);
        }

        [Test]
        public void ColliderNextToItsVisual_IsNotInvisibleWall()
        {
            var visual = Cube(0f, 0.5f);
            UnityEngine.Object.DestroyImmediate(visual.GetComponent<Collider>());
            new GameObject("Collision", typeof(BoxCollider)).transform.position = visual.transform.position;

            Assert.That(Scan(), Is.Empty);
        }

        [Test]
        public void MissingMeshAndMaterial_AreReported()
        {
            Cube(0f, 0.5f).GetComponent<MeshFilter>().sharedMesh = null;
            Cube(3f, 0.5f).GetComponent<MeshRenderer>().sharedMaterial = null;

            Assert.That(Scan().Select(i => i.Type),
                Is.EqualTo(new[] { IssueType.MissingMaterial, IssueType.MissingMesh }));
        }

        [Test]
        public void ObjectFarBelowWorld_IsReportedOnce()
        {
            var lost = Cube(0f, -250f);
            new GameObject("Child").transform.SetParent(lost.transform, false);

            ExpectSingle(IssueType.BelowWorld);
        }

        [Test]
        public void Report_ListsIssuesAndEscapesNames()
        {
            Cube(0f, 2.5f).name = "Crate|A";
            var report = MarkdownReport.Build(Scan(), new DateTime(2026, 1, 2, 3, 4, 0));

            Assert.That(report, Does.Contain("## Warning (1)"));
            Assert.That(report, Does.Contain("| FloatingObject | Untitled | Crate\\|A | Floating 2 m above the ground |"));
        }
    }
}
