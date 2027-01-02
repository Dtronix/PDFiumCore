# <img src="./src/PDFiumCore/icon.png" width="48"> PDFiumCore [![NuGet](https://img.shields.io/nuget/v/PDFiumCore.svg?maxAge=60)](https://www.nuget.org/packages/PDFiumCore) [![Action Workflow](https://github.com/Dtronix/PDFiumCore/actions/workflows/dotnet.yml/badge.svg)](https://github.com/Dtronix/PDFiumCore/actions)

PDFiumCore is a .NET Standard 2.0 wrapper for the [PDFium](https://pdfium.googlesource.com/pdfium/) library which includes the [binaries](https://github.com/bblanchon/pdfium-binaries) and header pinvoke bindings.

| | Architectures |
|---|---|
| Windows | x64, x86, arm64 |
| Linux (glibc and musl) | x64, x86, arm64, arm |
| macOS | x64, arm64 |
| Android | x64, x86, arm64, arm |

The tests run on Linux x64 and on Windows x64 and x86. The binaries for the other platforms are included as they are.

Bindings are generated from the binaries and header files created at [pdfium-binaries](https://github.com/bblanchon/pdfium-binaries) repository.

### Usage

The preferred way to use this project is to use the [Nuget Package](https://www.nuget.org/packages/PDFiumCore).  This will ensure all the proper bindings in the `*.deps.json` are generated and included for the targeted environments.

.NET Framework 4.6.1 and later can use the package too. Set the `PlatformTarget` of the application to `x64` or `x86`.

The methods are those of the PDFium headers, so their documentation applies. Some patterns need a word in C#.

#### Strings

PDFium takes and returns UTF-16 text through a pointer to its first character, which is a `ref ushort` here. Text which is passed has to end with a zero. Lengths are in bytes and include that zero.

```csharp
// Passing text
var text = "find me\0".ToCharArray();
var search = fpdf_text.FPDFTextFindStart(textPage, ref MemoryMarshal.Cast<char, ushort>(text.AsSpan())[0], 0, 0);

// Reading text: ask for the length first
ushort none = 0;
var bytes = fpdf_annot.FPDFAnnotGetFormFieldName(form, annotation, ref none, 0);
var buffer = new ushort[bytes / 2];
fpdf_annot.FPDFAnnotGetFormFieldName(form, annotation, ref buffer[0], bytes);
var name = new string(MemoryMarshal.Cast<ushort, char>(buffer).Slice(0, buffer.Length - 1));
```

`new string(ReadOnlySpan<char>)` needs .NET Standard 2.1. Use `.ToString()` on the span before that.

#### Passing null for a `ref` parameter

Some parameters may be null in C, for example to remove the appearance stream of an annotation:

```csharp
fpdf_annot.FPDFAnnotSetAP(annotation, 0, ref Unsafe.NullRef<ushort>());
```

#### Saving a document

```csharp
using var file = File.Create("copy.pdf");
using var writer = new FPDF_FILEWRITE_
{
    Version = 1,
    WriteBlock = (self, data, size) =>
    {
        var block = new byte[(int)size];
        Marshal.Copy(data, block, 0, block.Length);
        file.Write(block, 0, block.Length);
        return 1;
    }
};
fpdf_save.FPDF_SaveAsCopy(document, writer, 0);
```

An object with callbacks keeps them alive until it is disposed. Dispose it when PDFium no longer uses it.

#### Printing

Printing is not part of this library. PDFium prints only on Windows, and the bindings contain what works on every platform. Render the page to a bitmap, as `PDFiumCoreDemo` does, and print that.

### Build Requirements
- .NET SDK 8.0 or later

### Manual Building 

Execute the CreateBindingsPackage.bat

This will do the following:
 - Download the specified files at the passed pdfium-binaries API url.
 - Extracts the zip & tgz files into the `asset/libraries`directory.
 - Opens the pdfium-windows-x64 directory and parses the header files via CppSharp and generates ``PDFiumCore.cs`` in the current directory.
 - Copies the libraries and licenses into their respective ``src/PDFiumCore/runtimes`` directories.
 - Copies/Overrides ``src/PDFiumCore/PDFiumCore.cs`` with the newly generated ``PDFiumCore.cs``.

##### PDFiumCoreBindingsGenerator Parameters

PDFiumCoreBindingsGenerator.exe requires the following parameters:

 - [0] Set to either a specific Github API release ID for the `bblanchon/pdfium-binaries` project or `latest`. This is to determine the release version and binary assets to download.
 - [1] Set to true to download the libraries and generate the bindings.  Set to false to only download the libraries.
 - [2] Version to set the Version.Revision property to.  This is used for building patches. Usually set to "0"


### ToDo
 - Create an actual parser for the comments and generate functional C# method documentation.
 - Include documentation for more than just the public methods.

### Resources

https://pdfium.googlesource.com/pdfium/

https://github.com/bblanchon/pdfium-binaries

https://github.com/mono/CppSharp

### License
Matching the PDFium project, this project is released under [Apache-2.0 License](LICENSE).
