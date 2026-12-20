using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MuthanaRebabah.SceneDoctor
{
    public class SceneDoctorWindow : EditorWindow
    {
        [SerializeField] private ScanSettings settings = new();
        [SerializeField] private Vector2 scroll;

        // Null until the first scan.
        private List<SceneIssue> issues;

        [MenuItem("Tools/Scene Doctor")]
        public static void Open()
        {
            var window = GetWindow<SceneDoctorWindow>("Scene Doctor");
            window.minSize = new Vector2(420f, 260f);
        }

        private void OnEnable() => Undo.undoRedoPerformed += OnUndoRedo;

        private void OnDisable() => Undo.undoRedoPerformed -= OnUndoRedo;

        private void OnUndoRedo()
        {
            if (issues != null) Scan();
        }

        public void Scan()
        {
            issues = SceneScanner.ScanOpenScenes(settings);
            Repaint();
        }

        private void OnGUI()
        {
            DrawToolbar();
            DrawSettings();

            if (issues == null)
            {
                EditorGUILayout.HelpBox("Press Scan to check the open scenes.", MessageType.Info);
                return;
            }

            if (issues.Count == 0)
            {
                EditorGUILayout.HelpBox("No issues found. The scene is healthy.", MessageType.Info);
                return;
            }

            SceneIssue toFix = null;
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (var group in issues.GroupBy(i => i.Severity))
            {
                EditorGUILayout.LabelField($"{group.Key} ({group.Count()})", EditorStyles.boldLabel);
                foreach (var issue in group)
                {
                    if (DrawIssue(issue)) toFix = issue;
                }
                EditorGUILayout.Space();
            }
            EditorGUILayout.EndScrollView();

            // Fixing changes the list, so it waits until drawing is finished.
            if (toFix != null && IssueFixer.Fix(toFix))
            {
                Scan();
                GUIUtility.ExitGUI();
            }
        }

        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button("Scan", EditorStyles.toolbarButton, GUILayout.Width(80f)))
                    Scan();

                GUILayout.FlexibleSpace();

                using (new EditorGUI.DisabledScope(issues == null))
                {
                    if (GUILayout.Button("Export Markdown", EditorStyles.toolbarButton))
                        Export();
                }
            }
        }

        private void DrawSettings()
        {
            EditorGUILayout.Space(4f);
            settings.groundThreshold = EditorGUILayout.Slider(
                new GUIContent("Ground Threshold (m)", "How far an object may hover above or sink into the ground."),
                settings.groundThreshold, 0.01f, 2f);
            settings.belowWorldY = EditorGUILayout.FloatField(
                new GUIContent("Below World Y", "Objects under this height are reported as lost."),
                settings.belowWorldY);
            EditorGUILayout.Space(4f);
        }

        /// <returns>True when the user pressed the fix button.</returns>
        private static bool DrawIssue(SceneIssue issue)
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                using (new EditorGUI.DisabledScope(issue.Target == null))
                {
                    var icon = EditorGUIUtility.IconContent(GetIcon(issue.Severity)).image;
                    var title = ObjectNames.NicifyVariableName(issue.Type.ToString());
                    var content = new GUIContent($" {title}: {issue.ObjectPath}\n {issue.Message}", icon, "Select and frame");
                    if (GUILayout.Button(content, EditorStyles.label, GUILayout.Height(32f), GUILayout.MinWidth(100f)))
                        SelectAndFrame(issue.Target);
                }

                var fixLabel = IssueFixer.GetFixLabel(issue);
                return fixLabel != null &&
                       GUILayout.Button($"Fix: {fixLabel}", GUILayout.Width(90f), GUILayout.Height(32f));
            }
        }

        private static string GetIcon(Severity severity)
        {
            return severity switch
            {
                Severity.Error => "console.erroricon.sml",
                Severity.Warning => "console.warnicon.sml",
                _ => "console.infoicon.sml"
            };
        }

        private static void SelectAndFrame(GameObject target)
        {
            Selection.activeGameObject = target;
            EditorGUIUtility.PingObject(target);
            if (SceneView.lastActiveSceneView != null)
                SceneView.lastActiveSceneView.FrameSelected();
        }

        private void Export()
        {
            var path = EditorUtility.SaveFilePanel("Export Report", "", "scene-doctor-report.md", "md");
            if (!string.IsNullOrEmpty(path))
                File.WriteAllText(path, MarkdownReport.Build(issues, DateTime.Now));

            // The save dialog interrupts the current GUI layout.
            GUIUtility.ExitGUI();
        }
    }
}
