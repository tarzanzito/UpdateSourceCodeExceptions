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
        private static readonly string[] IgnoredFolderSuffixes = ["bin", "obj", ".vs", ".git"];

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
                    CreateZipFileBackup(commandLineOptions.RootDirectory, commandLineOptions.BackupZipFile);

                //ErrorCodeProvider
                IErrorCodeProvider errorCodeProvider = new ErrorCodeRegexProvider(commandLineOptions.CodePattern);

                //Process
                List<ExceptionErrorCodeRewriterStatistics> resultList = ProcessRootTree(commandLineOptions, errorCodeProvider);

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

        private static List<ExceptionErrorCodeRewriterStatistics> ProcessRootTree(CommandLineOptions commandLineOptions, IErrorCodeProvider errorCodeProvider)
        {
            List<ExceptionErrorCodeRewriterStatistics> resultList = new();

            //create instante for roo directory
            DirectoryInfo rootDirectoryInfo = new(commandLineOptions.RootDirectory.FullName);
            ProcessDirectory(rootDirectoryInfo, commandLineOptions, errorCodeProvider, resultList);

            return resultList;
        }

        private static void ProcessDirectory(DirectoryInfo directoryInfo, CommandLineOptions commandLineOptions, IErrorCodeProvider errorCodeProvider, List<ExceptionErrorCodeRewriterStatistics> resultList)
        {
            // 1. Processes all .cs files in the current Directory
            FileInfo[] fileInforray = directoryInfo.GetFiles("*.cs");

            foreach (FileInfo fileInfoItem in fileInforray)
            {
                if (fileInfoItem.Name.EndsWith(".Designer.cs", StringComparison.OrdinalIgnoreCase))
                    continue;

                ExceptionErrorCodeRewriterStatistics statistics = ProcessFile(fileInfoItem, commandLineOptions, errorCodeProvider);
                resultList.Add(statistics);
            }

            // 2. Recursively traverses subdirectories
            DirectoryInfo[] DirectoryInfoArray = directoryInfo.GetDirectories();
            foreach (DirectoryInfo directoryInfoItem in DirectoryInfoArray)
            {
                // 1. Ignore folders
                if (EndsWithAny(directoryInfoItem.Name, IgnoredFolderSuffixes))
                    continue;

                // 2.Recursive call to sub Directory
                ProcessDirectory(directoryInfoItem, commandLineOptions, errorCodeProvider, resultList);
            }
        }

        private static ExceptionErrorCodeRewriterStatistics ProcessFile(FileInfo fileInfo, CommandLineOptions commandLineOptions, IErrorCodeProvider errorCodeProvider)
        {
            //1. First - Backup file 
            if (commandLineOptions.BackupFiles)
                File.Copy(fileInfo.FullName, $"{fileInfo.FullName}.back", true);

            //2. read file
            SourceFileData sourceFileData = ReadSourceFile(fileInfo);

            //3. Process Source Code (CORE)
            string originalSourceCode = sourceFileData.Content;
            ErrorCodeSyntaxRewriter rewriter = new(errorCodeProvider);
            ExceptionErrorCodeRewriterResult result = rewriter.Process(fileInfo.FullName,
                commandLineOptions.RootDirectory.FullName, originalSourceCode);

            //4. Rewrite file with new content
            if (result.HasChanges && !commandLineOptions.DryRun)
            {
                TargetFileData targetFileData = new(fileInfo, sourceFileData.Encoding, result.ContentFiletResult);
                RewriteSourceFile(targetFileData);
            }

            return result.Statistics;
        }

        private static SourceFileData ReadSourceFile(FileInfo fileInfo)
        {
            //TODO: Detect Encoding

            string content = File.ReadAllText(fileInfo.FullName);

            Console.WriteLine($"File uploaded successfully. Total characters: {content.Length}");

            return new SourceFileData(fileInfo, DefaultEncoding, content);
        }

        private static void RewriteSourceFile(TargetFileData targetFileData)
        {
            File.WriteAllText(targetFileData.FileInfo.FullName, targetFileData.Content, targetFileData.Encoding);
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
            Console.WriteLine($"Root Folder to process : '{commandLineOptions.RootDirectory}'");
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
        private static bool EndsWithAny(string value, string[] suffixes)
        {
            foreach (string suffix in suffixes)
            {
                if (value.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        #endregion
    }
}


