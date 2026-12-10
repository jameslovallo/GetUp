using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using GetUp.Models;

namespace GetUp.Services
{
    /// <summary>Runs the winget CLI and parses its fixed-width table output.</summary>
    internal static class WingetService
{
        /// <summary>
        /// Lists every package WinGET can update (source = "winget"), sorted
        /// alphabetically by display name. Packages with an "Available" column
        /// value carry their pending version in <see cref="PackageInfo.LatestVersion"/>.
        /// </summary>
        public static async Task<IReadOnlyList<PackageInfo>> ScanAsync(CancellationToken cancellationToken = default)
        {
            string output = await RunWingetAsync(
                "list --accept-source-agreements --disable-interactivity",
                cancellationToken);

            return ParseListOutput(output)
                .Where(row => string.Equals(row.Source, "winget", StringComparison.OrdinalIgnoreCase))
                .Select(row => new PackageInfo
                {
                    Id = row.Id,
                    Name = row.Name,
                    Version = row.Version,
                    LatestVersion = string.IsNullOrWhiteSpace(row.Available) ? null : row.Available,
                })
                .GroupBy(package => package.Name, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First())
                .OrderBy(package => package.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        /// <summary>
        /// Upgrades one package silently, accepting package and source agreements.
        /// Per-package invocation (rather than --all) is what makes determinate
        /// overall progress possible: completed / total.
        /// </summary>
        public static async Task UpdatePackageAsync(string packageId, CancellationToken cancellationToken = default)
        {
            await RunWingetAsync(
                $"upgrade --id \"{packageId}\" --exact --silent --accept-package-agreements --accept-source-agreements",
                cancellationToken,
                captureOutput: false);
        }

        private static async Task<string> RunWingetAsync(
            string arguments,
            CancellationToken cancellationToken,
            bool captureOutput = true)
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = FindWinget(),
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = captureOutput,
                RedirectStandardError = captureOutput,
            };

            using var process = Process.Start(startInfo)
                ?? throw new InvalidOperationException("Failed to start winget.");

            if (captureOutput)
            {
                string output = await process.StandardOutput.ReadToEndAsync(cancellationToken);
                await process.WaitForExitAsync(cancellationToken);
                return output;
            }

            await process.WaitForExitAsync(cancellationToken);
            return process.ExitCode.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// winget ships as a WindowsApps execution alias; prefer its full path so
        /// launching it with UseShellExecute = false always resolves.
        /// </summary>
        private static string FindWinget()
        {
            string? localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string aliasPath = Path.Combine(localAppData, "Microsoft", "WindowsApps", "winget.exe");

            return File.Exists(aliasPath) ? aliasPath : "winget.exe";
        }

        private sealed record Row(string Name, string Id, string Version, string Available, string Source);

        /// <summary>
        /// Parses winget's table using the header line: each column starts at
        /// the character offset of its header word and runs to the next one.
        /// (The separator line winget prints is a single solid dash run, so it
        /// carries no column boundaries.)
        /// </summary>
        private static IReadOnlyList<Row> ParseListOutput(string output)
        {
            string[] lines = output.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');

            int separatorIndex = -1;
            for (int i = 1; i < lines.Length; i++)
            {
                if (IsSeparatorLine(lines[i]) &&
                    lines[i - 1].TrimStart().StartsWith("Name", StringComparison.OrdinalIgnoreCase))
                {
                    separatorIndex = i;
                    break;
                }
            }

            if (separatorIndex < 1)
            {
                return Array.Empty<Row>();
            }

            // Column offsets from the header words: Name, Id, Version, [Available,] Source
            string header = lines[separatorIndex - 1];
            var columns = new List<(string Name, int Start)>();
            foreach (System.Text.RegularExpressions.Match match in
                     System.Text.RegularExpressions.Regex.Matches(header, @"\S+"))
            {
                columns.Add((match.Value, match.Index));
            }

            int ColumnIndex(string name) => columns.FindIndex(
                c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));

            int nameIndex = ColumnIndex("Name");
            int idIndex = ColumnIndex("Id");
            int versionIndex = ColumnIndex("Version");
            int availableIndex = ColumnIndex("Available");
            int sourceIndex = ColumnIndex("Source");

            if (nameIndex < 0 || versionIndex < 0)
            {
                return Array.Empty<Row>();
            }

            string Cell(string line, int index)
            {
                if (index < 0 || index >= columns.Count)
                {
                    return string.Empty;
                }

                int start = columns[index].Start;
                if (start >= line.Length)
                {
                    return string.Empty;
                }

                int end = index + 1 < columns.Count
                    ? Math.Min(columns[index + 1].Start, line.Length)
                    : line.Length;

                return line.Substring(start, end - start).Trim();
            }

            var rows = new List<Row>();
            for (int i = separatorIndex + 1; i < lines.Length; i++)
            {
                string line = lines[i];
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                rows.Add(new Row(
                    Cell(line, nameIndex),
                    Cell(line, idIndex),
                    Cell(line, versionIndex),
                    Cell(line, availableIndex),
                    Cell(line, sourceIndex)));
            }

            return rows;
        }

        private static bool IsSeparatorLine(string line)
        {
            return line.Length > 10 && line.All(c => c == '-' || c == ' ');
        }
    }
}
