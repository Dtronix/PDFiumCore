using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using CppSharp;
using ICSharpCode.SharpZipLib.GZip;
using ICSharpCode.SharpZipLib.Tar;
using Newtonsoft.Json;

namespace PDFiumCoreBindingsGenerator
{
    class Program
    {
        private static readonly HttpClient Client = CreateClient();

        private class LibInfo
        {
            public string PackageName { get; }
            public string SourceLib { get; }
            public string DestinationLibPath { get; }
            public string ExtractedLibBaseDirectory { get; set; }
            public LibInfo(string packageName, string sourceLib, string destinationLibPath)
            {
                DestinationLibPath = destinationLibPath;
                PackageName = packageName;
                SourceLib = sourceLib;
            }

        }

        private static string GetRootDir()
        {
            var currentDir = Directory.GetCurrentDirectory();
            var dirInfo = new DirectoryInfo(currentDir);

            while (dirInfo?.Exists == true)
            {
                var files = dirInfo.GetFiles();

                if (files.Any(f => f.Name == "README.md"))
                    return dirInfo.FullName;

                dirInfo = dirInfo.Parent;
            }

            WriteError("Could not determine project root directory.");
            throw new Exception();
        }

        private static HttpClient CreateClient()
        {
            var client = new HttpClient();
            // The GitHub API refuses requests without a user agent.
            client.DefaultRequestHeaders.UserAgent.ParseAdd("PDFiumCoreBindingsGenerator");
            return client;
        }

        private static async Task<string> DownloadReleaseInfo(string url)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);

            // Without a token GitHub allows few requests per address, and its build machines share theirs with others.
            var token = Environment.GetEnvironmentVariable("GITHUB_TOKEN");
            if (!string.IsNullOrWhiteSpace(token))
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Trim());

            using var response = await Client.SendAsync(request);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsStringAsync();
        }

        static async Task Main(string[] args)
        {
            var gitubReleaseId = args.Length > 0 ? args[0] : "latest";
            var buildBindings = args.Length > 1 ? bool.Parse(args[1]) : true;
            var minorReleaseVersion = args.Length > 2 ? args[2] : "0";
            var pdfiumReleaseGithubUrl = "https://api.github.com/repos/bblanchon/pdfium-binaries/releases/"+ gitubReleaseId;
            var rootDir = GetRootDir();
            var solutionDir = Path.GetFullPath(Path.Combine(rootDir, "src"));
            var pdfiumProjectDir = Path.GetFullPath(Path.Combine(solutionDir, "PDFiumCore"));
            var destinationCsPath = Path.GetFullPath(Path.Combine(pdfiumProjectDir, "PDFiumCore.cs"));
            var destinationLibraryPath = Path.GetFullPath(Path.Combine(rootDir, "artifacts/libraries"));

            var win64Info = new LibInfo("pdfium-win-x64", "bin/pdfium.dll", "win-x64/native/");


            Console.WriteLine("Downloading PDFium release info...");
            var json = await DownloadReleaseInfo(pdfiumReleaseGithubUrl);

            Console.WriteLine("Downloaded. Reading PDFium release info...");
            var releaseInfo = JsonConvert.DeserializeObject<Release>(json);
            var versionTag = releaseInfo!.Name.Split(" ")[1];
            var versionParts = versionTag.Split(".");
            var version = new System.Version(
                int.Parse(versionParts[0]),
                int.Parse(versionParts[1]),
                int.Parse(versionParts[2]),
                int.Parse(minorReleaseVersion == "0" ? versionParts[3] : minorReleaseVersion));

            Console.WriteLine("Complete.");

            if(Directory.Exists(destinationLibraryPath))
                Directory.Delete(destinationLibraryPath, true);

            Directory.CreateDirectory(destinationLibraryPath);

            var win64Asset = releaseInfo.Assets.First(a => a.Name.ToLower().Contains(win64Info.PackageName));
            win64Info.ExtractedLibBaseDirectory = await DownloadAndExtract(win64Asset.BrowserDownloadUrl, destinationLibraryPath);

            if (buildBindings)
            {
                var generatedCsPath = Path.GetFullPath(Path.Combine(win64Info.ExtractedLibBaseDirectory, "PDFiumCore.cs"));
                // Build PDFium.cs from the windows x64 build header files.
                ConsoleDriver.Run(new PDFiumCoreLibrary(win64Info.ExtractedLibBaseDirectory));

                if (Directory.Exists(Path.Combine(pdfiumProjectDir, "runtimes")))
                    Directory.Delete(Path.Combine(pdfiumProjectDir, "runtimes"), true);

                // Add the additional build information in the header.
                var fileContents = BindingsPostProcessor.Process(File.ReadAllText(generatedCsPath));

                using (var fs = new FileStream(destinationCsPath, FileMode.Create, FileAccess.ReadWrite,
                    FileShare.None))
                using (var sw = new StreamWriter(fs))
                {
                    sw.WriteLine($"// Built from precompiled binaries at {releaseInfo.HtmlUrl}");
                    sw.WriteLine($"// Github release api {releaseInfo.Url}");
                    sw.WriteLine($"// PDFium version v{versionTag} {releaseInfo.TagName} [{releaseInfo.TargetCommitish}]");
                    sw.WriteLine($"// Built on: {DateTimeOffset.UtcNow:R}");
                    sw.Write(fileContents);
                }
            }

            if (buildBindings)
            {
                // Create the version file.
                // PDFiumVersion is the upstream w.x.y version used for bblanchon NuGet dependencies.
                // Version includes the revision segment and is used for the PDFiumCore package version.
                var pdfiumVersion = $"{versionParts[0]}.{versionParts[1]}.{versionParts[2]}";
                using (var stream = File.Create(Path.Combine(solutionDir, "Directory.Build.props")))
                using (var writer = new StreamWriter(stream))
                {
                    writer.WriteLine("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
                    writer.WriteLine("<Project>");
                    writer.WriteLine("  <PropertyGroup>");
                    writer.Write("    <Version>");
                    writer.Write(version);
                    writer.WriteLine("</Version>");
                    writer.Write("    <PDFiumVersion>");
                    writer.Write(pdfiumVersion);
                    writer.WriteLine("</PDFiumVersion>");
                    writer.WriteLine("  </PropertyGroup>");
                    writer.WriteLine("</Project>");
                }
            }

            using (var stream = File.Create(Path.Combine(rootDir, "download_package.sh")))
            using (var writer = new StreamWriter(stream))
            {
                writer.WriteLine("dotnet build src/PDFiumCoreBindingsGenerator/PDFiumCoreBindingsGenerator.csproj -c Release");
                writer.Write("dotnet ./src/PDFiumCoreBindingsGenerator/bin/Release/net8.0/PDFiumCoreBindingsGenerator.dll ");
                writer.Write(releaseInfo.Id);
                writer.WriteLine(" false");
            }
        }

        private static void WriteError(string error)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("Error: " + error);
            throw new Exception(error);
        }

        private static bool EnsureCopy(string sourcePath, string destinationPath)
        {
            if (!File.Exists(sourcePath))
            {
                WriteError($"Could not find {sourcePath}");
                return false;
            }

            File.Copy(sourcePath, destinationPath);
            return true;
        }

        public static void ExtractTGZ(string gzArchiveName, string destFolder)
        {
            using (Stream inStream = File.OpenRead(gzArchiveName))
            {
                Stream gzipStream = new GZipInputStream(inStream);

                using (var tarArchive = TarArchive.CreateInputTarArchive(gzipStream, Encoding.UTF8))
                {
                    tarArchive.ExtractContents(destFolder);
                }
            }
        }

        private static async Task<string> DownloadAndExtract(string downloadUrl, string baseDestination)
        {
            var uri = new Uri(downloadUrl);
            var filename = Path.GetFileName(uri.LocalPath);
            var fullFilePath = Path.Combine(baseDestination, filename);
            var destinationDirPath = Path.Combine(baseDestination, Path.GetFileNameWithoutExtension(filename));

            if (File.Exists(fullFilePath))
                File.Delete(fullFilePath);

            if (Directory.Exists(destinationDirPath))
                Directory.Delete(destinationDirPath, true);

            Console.WriteLine($"Downloading {filename}...");

            await using (var download = await Client.GetStreamAsync(downloadUrl))
            await using (var file = File.Create(fullFilePath))
                await download.CopyToAsync(file);

            Console.WriteLine("Download Complete. Unzipping...");

            if (filename.EndsWith(".zip"))
                ZipFile.ExtractToDirectory(fullFilePath, destinationDirPath);
            else
                ExtractTGZ(fullFilePath, destinationDirPath);

            Console.WriteLine("Unzip complete.");

            return destinationDirPath;
        }
    }
}