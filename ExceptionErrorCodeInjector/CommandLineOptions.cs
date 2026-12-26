using System;
using System.IO;
using System.IO.Compression;
using System.Text.RegularExpressions;

namespace ExceptionErrorCodeInjector
{
    //Negotiated with Gemini AI

    internal sealed class CommandLineOptions
    {
        public DirectoryInfo RootDirectory { get; init; }
        public string CodePattern { get; init; }
        public bool BackupFiles { get; init; }
        public bool BackupZip { get; init; }
        public FileInfo? BackupZipFile { get; init; }
        public bool OutputStatistics { get; init; }
        public FileInfo? StatisticsFile { get; init; }
        public bool DryRun { get; init; }

        public CommandLineOptions(DirectoryInfo rootDirectory, string codePattern, bool backupFiles, FileInfo? backupZipFile, FileInfo? statisticsFile, bool dryRun)
        {
            RootDirectory = rootDirectory;
            CodePattern = codePattern;
            BackupFiles = backupFiles && !dryRun;
            BackupZipFile = !dryRun ? backupZipFile : null;
            StatisticsFile = statisticsFile;
            DryRun = dryRun;

            OutputStatistics = StatisticsFile != null;
            BackupZip = backupZipFile != null && !dryRun;

            ValidateRootDirecory();
            ValidateCodePattern();
            ValidateBackupZipFile();
            ValidateStatisticsFile();
            ValidateDryRun();
        }

        private void ValidateRootDirecory()
        {
            if (RootDirectory == null)
                throw new ArgumentNullException("'Root Folder' is null.");

            if (!RootDirectory.Exists)
                throw new DirectoryNotFoundException($"Folder does not exist: [{RootDirectory.FullName}]");
        }

        private void ValidateCodePattern()
        {
            _ = new Regex(CodePattern); //throw exceptions
        }

        private void ValidateBackupZipFile()
        {
            if (BackupZipFile != null)
            {
                DirectoryInfo? zipDirectory = BackupZipFile.Directory;
                if (zipDirectory == null || !zipDirectory.Exists)
                    throw new DirectoryNotFoundException($"Destination folder for ZIP file does not exist: [{BackupZipFile.FullName}");
            }
        }

        private void ValidateStatisticsFile()
        {
            if (StatisticsFile != null)
            {
                DirectoryInfo? staDirectory = StatisticsFile.Directory;
                if (staDirectory == null || !staDirectory.Exists)
                    throw new DirectoryNotFoundException($"Destination folder for Statistics file does not exist: [{StatisticsFile.FullName}");
            }
        }

        private void ValidateDryRun()
        {
            if (DryRun)
            {
                if (StatisticsFile != null)
                    throw new DirectoryNotFoundException($"Run with option 'Dry Run' without Statistics file do not sence.");
            }
        }
    }
}
