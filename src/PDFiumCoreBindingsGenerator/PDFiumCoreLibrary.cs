using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using CppSharp;
using CppSharp.AST;
using CppSharp.AST.Extensions;
using CppSharp.Generators;

namespace PDFiumCoreBindingsGenerator
{
    class PDFiumCoreLibrary : ILibrary
    {
        private readonly string _directoryName;
        private readonly string _exeLocation;

        public PDFiumCoreLibrary(string directoryName)
        {
            _directoryName = directoryName;
            _exeLocation = Path.GetDirectoryName(typeof(PDFiumCoreLibrary).Assembly.Location);

        }


        public void Preprocess(Driver driver, ASTContext ctx)
        {
            // An array of strings, for which the generated code does not compile.
            ctx.FindClass("FPDF_LIBRARY_CONFIG_").First()
                .Fields.First(f => f.OriginalName == "m_pUserFontPaths").QualifiedType = VoidPointer();

            // A point is a structure written by hand, so that arrays of it can be passed. CppSharp would pass
            // a copy of it, which loses what native code writes into it and holds only one point.
            ctx.FindClass("FS_POINTF_").First().ExplicitlyIgnore();
            foreach (var parameter in ctx.TranslationUnits.SelectMany(u => u.Functions).SelectMany(f => f.Parameters))
            {
                if (parameter.Type.GetFinalPointee()?.Desugar() is TagType tag && tag.Declaration.OriginalName == "FS_POINTF_")
                    parameter.QualifiedType = VoidPointer();
            }
        }

        public void Postprocess(Driver driver, ASTContext ctx)
        {
            // The size of its fields depends on the operating system, so its properties are written by hand.
            foreach (var property in ctx.FindClass("FPDF_COLORSCHEME_").First().Properties)
                property.Ignore = true;
        }

        private static QualifiedType VoidPointer()
        {
            return new QualifiedType(new PointerType(new QualifiedType(new BuiltinType(PrimitiveType.Void))));
        }


        public void Setup(Driver driver)
        {
            var includeDirectory = Path.Combine(_directoryName, "include");

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                driver.ParserOptions.SetupMSVC(VisualStudioVersion.Latest);
            }

            var options = driver.Options;
            options.GeneratorKind = GeneratorKind.CSharp;
            //options.Verbose = true;
            options.CommentKind = CommentKind.BCPLSlash;
            options.OutputDir = _directoryName;

            // Native code reads every field, also those which the caller did not set.
            driver.Options.ZeroAllocatedMemory = cls => true;

            var module = options.AddModule("PDFiumCore");
            module.SharedLibraryName = "pdfium";

            // Ensure that the win32 includes are ignored.
            module.Undefines.Add("_WIN32");

            module.IncludeDirs.Add(Path.Combine(_exeLocation, "lib/clang/14.0.0/include"));
            module.IncludeDirs.Add(includeDirectory);
            module.IncludeDirs.Add(Path.Combine(includeDirectory, "cpp"));

            var dirinfo = new DirectoryInfo(includeDirectory);
            
            foreach (var file in dirinfo.GetFiles("*.h").OrderBy(f => f.Name))
            {
                if(file.Name == "fpdf_ext.h")
                    continue;

                module.Headers.Add(file.Name);
            }
        }

        public void SetupPasses(Driver driver)
        {
            driver.AddTranslationUnitPass(new FixCommentsPass());

        }
    }
}