using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using static System.Net.Mime.MediaTypeNames;

namespace ExceptionErrorCodeInjector
{
    internal class Program
    {
        private static readonly Encoding DefaultEncoding = Encoding.UTF8;

        //CommandLine
        //BackupConsoleApp.exe "C:\Data" --code-pattern "*.cs" --backup-files --backup-zip-file "C:\Backups\data.zip" --statistic-file "C:\Backups\stats.json"
        //BackupConsoleApp.exe "C:\Data" -p "*.cs" -f -z "C:\Backups\data.zip" -s "C:\Backups\stats.txt"

        public static int Main(string[] args)
        {
             AppInfo appInfo = AppInfoParser.Parse();
            Console.WriteLine($"{appInfo.AssemblyName} (v{appInfo.Version}), by {appInfo.Company}");

            try
            {
                //Validations
                CommandLineOptions commandLineOptions = ReadCommandLine(args);

                DisplayCommandLine(commandLineOptions);

                //Zip backups
                if (commandLineOptions.BackupZip)
                    CreateZipFileBackup(commandLineOptions.RootFolder, commandLineOptions.BackupZipFile);

                //ErrorCodeProvider
                IErrorCodeProvider errorCodeProvider = new ErrorCodeRegexProvider(commandLineOptions.CodePattern);

                //Process
                List<ExceptionErrorCodeRewriterStatistics> resultList = ProcessRootFolder(commandLineOptions, errorCodeProvider);

                //Statistcs
                if (commandLineOptions.OutputStatistics)
                    ExportResults(commandLineOptions.StatisticsFile, resultList);

            }
            catch (HelpCommandLineParserException)
            {
                CommandLineParser.PrintHelp(appInfo.ExecutableName);
                return 0;
            }
            catch (UsageCommandLineParserException ex)
            {
                CommandLineParser.PrintUsage(appInfo.ExecutableName);
                Console.WriteLine($"Error: {ex.Message}\n");
                return 1;
            }
            catch (Exception ex)
            {
                Console.WriteLine("Program terminated with error. (exit code 1).\n");
                Console.WriteLine($"Error: {ex.Message}\n");
                Console.WriteLine($"Trace: {ex.StackTrace}\n");
                return 1;
            }
            
            Console.WriteLine("Program finished successfully (exit code: 0)");

            return 0;
        }

        #region Process

        private static List<ExceptionErrorCodeRewriterStatistics> ProcessRootFolder(CommandLineOptions commandLineOptions, IErrorCodeProvider errorCodeProvider)
        {
            List<ExceptionErrorCodeRewriterStatistics> resultList = new();

            string rootFolder = commandLineOptions.RootFolder.FullName;
            ProcessDirectory(rootFolder, rootFolder, errorCodeProvider, commandLineOptions.BackupFiles, commandLineOptions.DryRun, resultList);

            return resultList;
        }

        private static void ProcessDirectory(string currentDir, string rootDir, IErrorCodeProvider errorCodeProvider, bool backupFiles, bool dryRun, List<ExceptionErrorCodeRewriterStatistics> resultList)
        {
            // 1. Processes all .cs files in the current Directory
            string[] fileArray = Directory.GetFiles(currentDir, "*.cs");
            foreach (string fullFileName in fileArray)
            {
                if (fullFileName.EndsWith(".Designer.cs", StringComparison.OrdinalIgnoreCase))
                    continue;

                ExceptionErrorCodeRewriterStatistics statistics = ProcessFile(fullFileName, rootDir, errorCodeProvider, backupFiles, dryRun);
                resultList.Add(statistics);
            }

            // 2. Recursively traverses subdirectories
            string[] dirArray = Directory.GetDirectories(currentDir);
            foreach (string fullDirName in dirArray)
            {
                string dirName = Path.GetFileName(fullDirName);

                // 2.1. Ignore unwanted folders before making the recursive call
                if (dirName.Equals("bin", StringComparison.OrdinalIgnoreCase)
                    || dirName.Equals("obj", StringComparison.OrdinalIgnoreCase)
                    || dirName.Equals(".vs", StringComparison.OrdinalIgnoreCase)
                    || dirName.Equals(".git", StringComparison.OrdinalIgnoreCase))
                    continue;

                // 2.2. Recursive call to sub Directory
                ProcessDirectory(fullDirName, rootDir, errorCodeProvider, backupFiles, dryRun, resultList);
            }
        }

        private static ExceptionErrorCodeRewriterStatistics ProcessFile(string fullFileName, string rootDir, IErrorCodeProvider errorCodeProvider, bool backupFiles, bool dryRun)
        {
            //1. First - Backup file 
            if (backupFiles)
                File.Copy(fullFileName, $"{fullFileName}.back", true);

            //2. read file
            SourceFileData sourceFileData = ReadSourceFile(fullFileName);

            //3. Process Source Code (CORE)
            string originalSourceCode = sourceFileData.Content;
            ErrorCodeSyntaxRewriter rewriter = new(errorCodeProvider);
            ExceptionErrorCodeRewriterResult result = rewriter.Process(fullFileName, rootDir, originalSourceCode);

            //4. Rewrite file with new content
            if (result.HasChanges && !dryRun)
            {
                TargetFileData targetFileData = new(sourceFileData.Name, sourceFileData.Encoding, result.ContentFiletResult);
                RewriteSourceFile(targetFileData);
            }

            return result.Statistics;
        }

        private static SourceFileData ReadSourceFile(string fullFileName)
        {
            //TODO: Detect Encoding

            string content = File.ReadAllText(fullFileName);

            Console.WriteLine($"File uploaded successfully. Total characters: {content.Length}");

            return new SourceFileData(fullFileName, DefaultEncoding, content);
        }

        private static void RewriteSourceFile(TargetFileData targetFileData)
        {
            File.WriteAllText(targetFileData.Name, targetFileData.Content, targetFileData.Encoding);
        }

        #endregion

        #region Support

        private static CommandLineOptions ReadCommandLine(string[] args)
        {
            CommandLineOptions options = CommandLineParser.Parse(args);

            return options;
        }

        private static void DisplayCommandLine(CommandLineOptions commandLineOptions)
        {
            Console.WriteLine($"Root Folder to process : [{commandLineOptions.RootFolder}]");
            Console.WriteLine($"Code Pattern to apply  : '{commandLineOptions.CodePattern}'");
            Console.WriteLine($"Back each file before  : '{commandLineOptions.BackupFiles}'");
            Console.WriteLine($"Back to zip file before: '{commandLineOptions.BackupZip}'");
            Console.WriteLine($"Back zip file name     : '{commandLineOptions.BackupZipFile}'");
            Console.WriteLine($"OutputStatistics       : '{commandLineOptions.OutputStatistics}'");
            Console.WriteLine($"Statistics file name   : '{commandLineOptions.StatisticsFile}'");
            
            if (commandLineOptions.DryRun)
            {
                Console.WriteLine($" Set Backup zip   to 'false'");
                Console.WriteLine($" Set Backup files to 'false'");
            }

            Console.WriteLine("");
        }

        private static void CreateZipFileBackup(DirectoryInfo projectFolder, FileInfo? fileInfo)
        {
            if (fileInfo == null)
                return;

            //string fileName = Path.GetFileName(rootDir);
            //string targetZipFile = Path.Combine(rootDir, $"{fileName}.zip");

            //if (fileInfo.Exists)
            //    fileInfo.Delete(); 

            using ZipBuilder zipBuilder = new();
            zipBuilder.Compress(projectFolder, fileInfo, "bin, obj, .git, .vs");
        }

        private static void ExportResults(FileInfo? fileInfo, List<ExceptionErrorCodeRewriterStatistics> statisticList)
        {
            if (fileInfo == null)
                throw new NullReferenceException($"{nameof(fileInfo)} is null.");

            if (fileInfo.Exists)
                fileInfo.Delete();

            //Object topLevel = new
            //{
            //    Name = "RewriterReport",
            //    StatisticList = statisticList
            //};

            JsonSerializerOptions options = new()
            {
                WriteIndented = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            };

            // 1. Serializa diretamente para bytes UTF-8 (sem BOM) usando o Source Generator
            //byte[] utf8Bytes = JsonSerializer.SerializeToUtf8Bytes(statisticList, opcoes);

            string jsonString = JsonSerializer.Serialize(statisticList, options);
            File.WriteAllText(fileInfo.FullName, jsonString);

            //2. 100% garantido sem BOM em qualquer versão do .NET:
            //File.WriteAllText("e:\\utilizador.json", jsonString, new System.Text.UTF8Encoding(false));
        }

        private static void ExportResultsCsv(FileInfo? fileInfo, List<ExceptionErrorCodeRewriterStatistics> statisticList)
        {
            if (fileInfo == null)
                throw new NullReferenceException($"{nameof(fileInfo)} is null.");

            string csvFileName = $"{fileInfo.FullName}.csv";

            if (File.Exists(csvFileName))
                File.Delete(csvFileName);

            UTF8Encoding encoding = new(encoderShouldEmitUTF8Identifier: true);
            using StreamWriter writer = new(csvFileName, false, encoding);

            string[] headers =
                [
                "ShortFileName",
                "FullFileName",
                "UpdatedCount",
                "SkippedCount",
                "Key",
                "ErrorCode",
                "Updated",
                "ExpressionTextParent",
                "ExpressionTextBefore",
                "ExpressionTextAfter"
                ];

            string firstLine = string.Join(';', headers);

            writer.WriteLine(firstLine);

            foreach (ExceptionErrorCodeRewriterStatistics item in statisticList)
            {
                string shortFileName = FormatCsvText(item.ShortFileName);
                string fullFileName = FormatCsvText(item.FullFileName);

                foreach (KeyValuePair<int, ExceptionErrorCodeRewriterStatisticElement> elem in item.StatisticDict)
                {
                    string line = string.Join(";",
                        shortFileName,
                        fullFileName,
                        item.UpdatedCount,
                        item.SkippedCount,
                        elem.Key,
                        FormatCsvText(elem.Value.ErrorCode),
                        elem.Value.Updated,
                        FormatCsvText(elem.Value.ExpressionTextParent),
                        FormatCsvText(elem.Value.ExpressionTextBefore),
                        FormatCsvText(elem.Value.ExpressionTextAfter));

                    writer.WriteLine(line);
                }
            }
        }

        private static string FormatCsvText(string text)
        {
            return $"\"{text.Replace("\"", "\"\"")}\"";
        }

        #endregion
    }
}


