using UnityEngine;

namespace MuthanaRebabah.SceneDoctor
{
    public enum Severity
    {
        Error,
        Warning,
        Info
    }

    public enum IssueType
    {
        MissingScript,
        MissingMaterial,
        MissingMesh,
        FloatingObject,
        BuriedObject,
        DuplicateCollider,
        OverlappingColliders,
        InvisibleWall,
        BelowWorld
    }

    /// <summary>One problem found in an open scene.</summary>
    public class SceneIssue
    {
        public IssueType Type { get; }
        public Severity Severity { get; }
        public GameObject Target { get; }
        public string Message { get; }

        // Stored as text so a report still reads correctly after the object is deleted.
        public string SceneName { get; }
        public string ObjectPath { get; }

        /// <summary>The redundant collider, for <see cref="IssueType.DuplicateCollider"/>.</summary>
        public Collider Collider { get; set; }

        /// <summary>Vertical move that puts the object on the ground, for floating and buried objects.</summary>
        public float GroundOffset { get; set; }

        public SceneIssue(IssueType type, Severity severity, GameObject target, string message)
        {
            Type = type;
            Severity = severity;
            Target = target;
            Message = message;
            SceneName = string.IsNullOrEmpty(target.scene.name) ? "Untitled" : target.scene.name;
            ObjectPath = GetPath(target.transform);
        }

        private static string GetPath(Transform transform)
        {
            var path = transform.name;
            while ((transform = transform.parent) != null)
                path = transform.name + "/" + path;
            return path;
        }
    }
}
