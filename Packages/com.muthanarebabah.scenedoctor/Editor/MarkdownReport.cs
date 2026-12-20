using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace MuthanaRebabah.SceneDoctor
{
    public static class MarkdownReport
    {
        public static string Build(IReadOnlyCollection<SceneIssue> issues, DateTime date)
        {
            var report = new StringBuilder();
            report.Append("# Scene Doctor Report\n\n");
            report.Append($"Date: {date.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)}\n\n");

            if (issues.Count == 0)
                return report.Append("No issues found.\n").ToString();

            report.Append($"{issues.Count} issue(s) found.\n");
            foreach (var group in issues.GroupBy(i => i.Severity).OrderBy(g => g.Key))
            {
                report.Append($"\n## {group.Key} ({group.Count()})\n\n");
                report.Append("| Issue | Scene | Object | Details |\n|---|---|---|---|\n");
                foreach (var issue in group)
                    report.Append($"| {issue.Type} | {Escape(issue.SceneName)} | {Escape(issue.ObjectPath)} | {Escape(issue.Message)} |\n");
            }
            return report.ToString();
        }

        // Object names may contain characters that would break the table.
        private static string Escape(string text)
        {
            return text.Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");
        }
    }
}
