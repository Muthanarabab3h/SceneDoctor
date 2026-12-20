using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MuthanaRebabah.SceneDoctor
{
    /// <summary>Applies the fixes that are safe to automate. Every fix can be undone.</summary>
    public static class IssueFixer
    {
        /// <summary>Label of the available fix, or null when the issue needs a human decision.</summary>
        public static string GetFixLabel(SceneIssue issue)
        {
            if (issue.Target == null) return null;

            switch (issue.Type)
            {
                case IssueType.MissingScript:
                    // Scripts that come from a prefab have to be removed in the prefab itself.
                    return PrefabUtility.IsPartOfPrefabInstance(issue.Target) ? null : "Remove";
                case IssueType.DuplicateCollider:
                    return issue.Collider != null ? "Remove" : null;
                case IssueType.FloatingObject:
                case IssueType.BuriedObject:
                    return "Snap";
                default:
                    return null;
            }
        }

        public static bool Fix(SceneIssue issue)
        {
            if (GetFixLabel(issue) == null) return false;

            Undo.IncrementCurrentGroup();
            switch (issue.Type)
            {
                case IssueType.MissingScript:
                    // RegisterCompleteObjectUndo does not restore the missing component and can crash the editor on undo.
                    Undo.RegisterFullObjectHierarchyUndo(issue.Target, "Remove Missing Scripts");
                    GameObjectUtility.RemoveMonoBehavioursWithMissingScript(issue.Target);
                    break;
                case IssueType.DuplicateCollider:
                    Undo.DestroyObjectImmediate(issue.Collider);
                    break;
                case IssueType.FloatingObject:
                case IssueType.BuriedObject:
                    Undo.RecordObject(issue.Target.transform, "Snap To Ground");
                    issue.Target.transform.position += Vector3.up * issue.GroundOffset;
                    break;
            }

            Undo.FlushUndoRecordObjects();
            EditorSceneManager.MarkSceneDirty(issue.Target.scene);
            return true;
        }
    }
}
