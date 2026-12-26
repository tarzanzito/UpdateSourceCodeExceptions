using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;

namespace ExceptionErrorCodeInjector
{
    //Negotiated with Gemini AI

    internal sealed class UsageCommandLineParserException(Exception inner) : Exception(inner.Message, inner);

    internal sealed class HelpCommandLineParserException() : Exception("Help was requested.");

    internal static class CommandLineParser
    {
        #region Constantes

        private const string DefaultErrorCodePattern = @"^\[ERR-[A-Z][0-9][A-Z][0-9][A-Z]\] $";
        //or private const string DefaultErrorCodePattern = @"\[ERR-[A-Z][0-9][A-Z][0-9][A-Z]\] ";

        private const string HelpLongOption = "--help";
        private const string HelpShortOption = "-h";
        private const string CodePatternLongOption = "--code-pattern";
        private const string CodePatternShortOption = "-p";
        private const string BackupFilesLongOption = "--backup-files";
        private const string BackupFilesShortOption = "-f";
        private const string BackupZipLongOption = "--backup-zip-file";
        private const string BackupZipShortOption = "-z";
        private const string StatisticFileLongOption = "--statistic-file";
        private const string StatisticFileShortOption = "-s";
        private const string DryRunLongOption = "--dry-run";
        private const string DryRunShortOption = "-n";

        #endregion

        #region Public Static Methods

        public static CommandLineOptions Parse(string[] args)
        {
            try
            {
                if (args == null || args.Length == 0)
                    throw new ArgumentException("The 'ProjectFolder' argument is required.");

                //Help
                if (args.Length == 1 && IsHelpOption(args[0]))
                    throw new HelpCommandLineParserException();

                //Root folder
                string rootFolderPath = args[0];

                if (string.IsNullOrWhiteSpace(rootFolderPath) || IsOption(rootFolderPath))
                    throw new ArgumentException("The first argument must be the path to 'RootFolder'.");

                DirectoryInfo rootFolder = new(Path.GetFullPath(rootFolderPath));

                string codePattern = DefaultErrorCodePattern;
                bool backupFiles = false;
                FileInfo? zipFile = null;
                FileInfo? statisticFile = null;
                bool dryRun = false;

                for (int i = 1; i < args.Length; i++)
                {
                    string current = args[i];

                    //CodePattern
                    if (IsCodePatternOption(current))
                    {
                        if (i + 1 >= args.Length || IsOption(args[i + 1]))
                           throw new ArgumentException($"Missing pattern value after [{current}].");

                        i++;

                        if (!string.IsNullOrWhiteSpace(args[i]))
                            codePattern = args[i];

                        continue;
                    }

                    //BackupFiles
                    if (IsBackupFilesOption(current))
                    {
                        backupFiles = true;
                        continue;
                    }

                    //BackupZip
                    if (IsBackupZipOption(current))
                    {
                        if (i + 1 >= args.Length || IsOption(args[i + 1]))
                            throw new ArgumentException($"Missing fullFileName after [{current}].");

                        i++;

                        zipFile = new FileInfo(Path.GetFullPath(args[i]));

                        continue;
                    }

                    if (IsStatisticFileOption(current))
                    {
                        if (i + 1 >= args.Length || IsOption(args[i + 1]))
                            throw new ArgumentException($"Missing fullFileName after [{current}].");

                        i++;

                        statisticFile = new FileInfo(Path.GetFullPath(args[i]));

                        continue;
                    }

                    //BackupFiles
                    if (IsDryRunOption(current))
                    {
                        dryRun = true;
                        continue;
                    }

                    throw new ArgumentException($"Unknown argument: [{current}]");
                }

                return new CommandLineOptions(rootFolder, codePattern, backupFiles, zipFile, statisticFile, dryRun);
            }
            catch(HelpCommandLineParserException)
            {
                throw;
            }
            catch(Exception ex)
            {
                throw new UsageCommandLineParserException(ex);
            }
        }

        public static void PrintUsage(string executableName)
        {
            Console.WriteLine("Usage:");
            Console.WriteLine(
                $"  {executableName} <rootFolder> " +
                $"[{CodePatternShortOption} | {CodePatternLongOption} <pattern>] " +
                $"[{BackupFilesShortOption} | {BackupFilesLongOption}] " +
                $"[{BackupZipShortOption} | {BackupZipLongOption} <fullFileName>] " +
                $"[{StatisticFileShortOption} | {StatisticFileLongOption} <fullFileName>]\n");
        }

        public static void PrintHelp(string executableName)
        {
            Console.WriteLine($"""

        Objective:
          - Starting from an initial folder, process all C# source code files within a directory tree by adding unique error codes to the beginning of each exception.
          - The error code is defined by 'code-pattern'.
          - Default Code-Pattern: '^\[ERR-[A-Z][0-9][A-Z][0-9][A-Z]\] $'

        Usage:
          {executableName} <source-directory> [options]

        Arguments:
          <source-directory>              Path to the root folder to process (required).

        Options:
          -p, --code-pattern <pattern>    Pattern for ErrorCode.
          -f, --backup-files              Create an individual backup before processing each file (in the same folder).
          -z, --backup-zip-file <path>    First, create a backup of all files into a ZIP archive at the specified file path.
          -s, --statistic-file <path>     Write final statistics to a file (.json).
          -h, --help                      Show this help message and exit.

        Examples:
          BackupConsoleApp.exe "C:\Source" --code-pattern "regexPattern" --backup-files --backup-zip-file "C:\Backups\data.zip" --statistic-file "C:\stats.json"
          BackupConsoleApp.exe "C:\Source" -p "regexPattern" -f -z "C:\backups.zip" -s "C:\stats.txt"

        """);

        }

        #endregion

        #region Private Static Methods

        private static bool IsOption(string token)
        {
            return token.StartsWith('-');
        }

        private static bool IsHelpOption(string token)
        {
            return string.Equals(token, HelpLongOption, StringComparison.OrdinalIgnoreCase)
                || string.Equals(token, HelpShortOption, StringComparison.Ordinal);
        }

        private static bool IsBackupFilesOption(string token)
        {
            return string.Equals(token, BackupFilesLongOption, StringComparison.OrdinalIgnoreCase)
                || string.Equals(token, BackupFilesShortOption, StringComparison.Ordinal);
        }

        private static bool IsBackupZipOption(string token)
        {
            return string.Equals(token, BackupZipLongOption, StringComparison.OrdinalIgnoreCase)
                || string.Equals(token, BackupZipShortOption, StringComparison.Ordinal);
        }

        private static bool IsCodePatternOption(string token)
        {
            return string.Equals(token, CodePatternLongOption, StringComparison.OrdinalIgnoreCase)
                || string.Equals(token, CodePatternShortOption, StringComparison.Ordinal);
        }

        private static bool IsStatisticFileOption(string token)
        {
            return string.Equals(token, StatisticFileLongOption, StringComparison.OrdinalIgnoreCase)
                || string.Equals(token, StatisticFileShortOption, StringComparison.Ordinal);
        }

        private static bool IsDryRunOption(string token)
        {
            return string.Equals(token, DryRunLongOption, StringComparison.OrdinalIgnoreCase)
                || string.Equals(token, DryRunShortOption, StringComparison.Ordinal);
        }

        #endregion
    }
}
