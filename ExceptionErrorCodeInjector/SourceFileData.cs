using System;
using System.IO;
using System.Text;

namespace ExceptionErrorCodeInjector
{
    //Operation: "clean up the 'functional paradigm' and the bad ideas of 'Mads Torgersen'"
    //record: I'm not interested
    //expression-bodied property '=>': I'm not interested

    internal sealed class SourceFileData
    {
        public FileInfo FileInfo { get; }
        public Encoding Encoding { get; }
        public string Content { get; }

        public SourceFileData(FileInfo fileInfo, Encoding encoding, string content)
        {
            FileInfo = fileInfo;
            Encoding = encoding;
            Content = content;
        }
    }
}
