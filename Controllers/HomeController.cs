using System.Net;
using System.Runtime.InteropServices;
using Microsoft.AspNetCore.Mvc;

namespace FileExplorerApp.Controllers
{
    public class HomeController : Controller
    {
        private readonly string _baseFolderPath = @"C:\PDFReports";
        private readonly string _networkFolderPath = @"\\192.168.0.75\PDFReports";

        public IActionResult Login()
        {
            return View();
        }

        [HttpPost]
        public IActionResult Login(string username, string password)
        {
            // Check if the provided credentials match the expected values
            if (username == "reportsaag" && password == "raag123")
            {
                // Redirect to Index action on successful login
                return RedirectToAction("Index");
            }
            else
            {
                // Add error message to ViewBag and return the login view
                ViewBag.Error = "Invalid username or password.";
                return View();
            }
        }

        public IActionResult Index()
        {
            var files = new List<FileModel>();
            bool useNetworkPath = false;

            try
            {
                if (Directory.Exists(_baseFolderPath))
                {
                    var fileInfos = new DirectoryInfo(_baseFolderPath).GetFiles();
                    files = fileInfos.Select(f => new FileModel
                    {
                        Name = f.Name,
                        Type = f.Extension.TrimStart('.').ToLower(),
                        Size = FormatSize(f.Length),
                        FullPath = Path.Combine(_baseFolderPath, f.Name)
                    }).ToList();
                }
                else
                {
                    useNetworkPath = true;
                }
            }
            catch (Exception ex)
            {
                useNetworkPath = true;
                ViewBag.Error = $"Local path error: {ex.Message}. Trying network share...";
            }

            if (useNetworkPath)
            {
                try
                {
                    using (var impersonation = new NetworkConnection(_networkFolderPath, new NetworkCredential(@"aliakbar\it", "it@it123")))
                    {
                        if (Directory.Exists(_networkFolderPath))
                        {
                            var fileInfos = new DirectoryInfo(_networkFolderPath).GetFiles();
                            files = fileInfos.Select(f => new FileModel
                            {
                                Name = f.Name,
                                Type = f.Extension.TrimStart('.').ToLower(),
                                Size = FormatSize(f.Length),
                                FullPath = Path.Combine(_networkFolderPath, f.Name)
                            }).ToList();
                        }
                        else
                        {
                            ViewBag.Error = $"Folder not found at {_networkFolderPath}";
                        }
                    }
                }
                catch (Exception ex)
                {
                    ViewBag.Error = ViewBag.Error != null
                        ? $"{ViewBag.Error} Network share error: {ex.Message}"
                        : $"Network share error: {ex.Message}";
                }
            }

            return View(files);
        }

        [HttpGet]
        public IActionResult Download(string filePath)
        {
            if (string.IsNullOrEmpty(filePath))
            {
                return BadRequest("File path is invalid.");
            }

            string normalizedFilePath = Path.GetFullPath(filePath);
            string normalizedBasePath = Path.GetFullPath(_baseFolderPath);
            string normalizedNetworkPath = Path.GetFullPath(_networkFolderPath);

            if (!normalizedFilePath.StartsWith(normalizedBasePath) && !normalizedFilePath.StartsWith(normalizedNetworkPath))
            {
                return Forbid();
            }

            if (!System.IO.File.Exists(filePath))
            {
                return NotFound("File not found.");
            }

            try
            {
                if (filePath.StartsWith(_networkFolderPath, StringComparison.OrdinalIgnoreCase))
                {
                    using (var impersonation = new NetworkConnection(_networkFolderPath, new NetworkCredential(@"aliakbar\it", "it@it123")))
                    {
                        var fileBytes = System.IO.File.ReadAllBytes(filePath);
                        var fileName = Path.GetFileName(filePath);
                        return File(fileBytes, "application/octet-stream", fileName);
                    }
                }
                else
                {
                    var fileBytes = System.IO.File.ReadAllBytes(filePath);
                    var fileName = Path.GetFileName(filePath);
                    return File(fileBytes, "application/octet-stream", fileName);
                }
            }
            catch (Exception ex)
            {
                return StatusCode(500, $"Error downloading file: {ex.Message}");
            }
        }

        private string FormatSize(long bytes)
        {
            string[] sizes = { "B", "KB", "MB", "GB" };
            double len = bytes;
            int order = 0;
            while (len >= 1024 && order < sizes.Length - 1)
            {
                order++;
                len /= 1024;
            }
            return $"{len:0.##} {sizes[order]}";
        }
    }

    public class FileModel
    {
        public string Name { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public string Size { get; set; } = string.Empty;
        public string FullPath { get; set; } = string.Empty;
    }

    public class NetworkConnection : IDisposable
    {
        private readonly string _networkPath;

        public NetworkConnection(string networkPath, NetworkCredential credentials)
        {
            _networkPath = networkPath;
            var netResource = new WNetResource
            {
                Scope = ResourceScope.GlobalNetwork,
                ResourceType = ResourceType.Disk,
                DisplayType = ResourceDisplaytype.Share,
                RemoteName = networkPath
            };

            var result = WNetAddConnection2(
                netResource,
                credentials.Password,
                credentials.UserName,
                0);

            if (result != 0)
            {
                throw new System.ComponentModel.Win32Exception(result, "Error connecting to remote share");
            }
        }

        public void Dispose()
        {
            WNetCancelConnection2(_networkPath, 0, true);
        }

        [StructLayout(LayoutKind.Sequential)]
        private class WNetResource
        {
            public ResourceScope Scope;
            public ResourceType ResourceType;
            public ResourceDisplaytype DisplayType;
            public int Usage;
            public string? LocalName;
            public string? RemoteName;
            public string? Comment;
            public string? Provider;
        }

        [DllImport("mpr.dll")]
        private static extern int WNetAddConnection2(
            WNetResource netResource,
            string? password,
            string? username,
            int flags);

        [DllImport("mpr.dll")]
        private static extern int WNetCancelConnection2(
            string name,
            int flags,
            bool force);
    }

    public enum ResourceScope
    {
        Connected = 1,
        GlobalNetwork,
        Remembered,
        Recent,
        Context
    }

    public enum ResourceType
    {
        Any = 0,
        Disk = 1,
        Print = 2,
        Reserved = 8
    }

    public enum ResourceDisplaytype
    {
        Generic = 0x0,
        Domain = 0x1,
        Server = 0x2,
        Share = 0x3,
        File = 0x4,
        Group = 0x5,
        Network = 0x6,
        Root = 0x7,
        Shareadmin = 0x8,
        Directory = 0x9,
        Tree = 0xA,
        Ndscontainer = 0xB
    }
}