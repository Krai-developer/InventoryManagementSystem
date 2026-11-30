using System;
using System.Drawing;
using System.IO;

namespace InventoryManagementSystem.Database
{
    /// <summary>
    /// Copies selected product images into %LocalAppData%\InventoryPro\ProductImages\
    /// using portable relative paths ("ProductImages\<file>"), so images remain intact
    /// even if the original file in Downloads/Desktop is moved or deleted, and can be
    /// embedded/restored inside JSON database backups across PCs.
    /// </summary>
    public static class ImageStorageHelper
    {
        private const string RelativePrefix = "ProductImages";

        public static string ImagesDirectory
        {
            get
            {
                string dir = Path.Combine(AppSettings.AppDataDirectory, RelativePrefix);
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                return dir;
            }
        }

        /// <summary>
        /// Copies an image file into the managed ProductImages folder and returns its portable relative path.
        /// </summary>
        public static string ImportProductImage(string sourceFilePath, string? skuHint = null)
        {
            if (string.IsNullOrWhiteSpace(sourceFilePath) || !File.Exists(sourceFilePath))
                return string.Empty;

            // Validate it is a readable image first
            using (var fs = new FileStream(sourceFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var _ = Image.FromStream(fs))
            {
            }

            string ext = Path.GetExtension(sourceFilePath);
            if (string.IsNullOrWhiteSpace(ext)) ext = ".png";

            string safePrefix = string.Empty;
            if (!string.IsNullOrWhiteSpace(skuHint))
            {
                foreach (char c in skuHint.Trim())
                {
                    if (char.IsLetterOrDigit(c) || c == '-' || c == '_')
                        safePrefix += c;
                }
            }
            if (string.IsNullOrWhiteSpace(safePrefix)) safePrefix = "prod";

            string fileName = $"{safePrefix}_{Guid.NewGuid().ToString("N")[..8]}{ext.ToLowerInvariant()}";
            string destFullPath = Path.Combine(ImagesDirectory, fileName);

            File.Copy(sourceFilePath, destFullPath, overwrite: true);
            return Path.Combine(RelativePrefix, fileName);
        }

        /// <summary>
        /// Resolves either a portable relative path ("ProductImages\...") or a legacy absolute path to an existing file.
        /// </summary>
        public static string? ResolveImagePath(string? storedPath)
        {
            if (string.IsNullOrWhiteSpace(storedPath))
                return null;

            string trimmed = storedPath.Trim();

            if (!Path.IsPathRooted(trimmed))
            {
                string candidate = Path.Combine(AppSettings.AppDataDirectory, trimmed);
                if (File.Exists(candidate))
                    return candidate;
            }

            if (File.Exists(trimmed))
                return trimmed;

            // Fallback: check by filename inside ImagesDirectory
            string fileName = Path.GetFileName(trimmed);
            if (!string.IsNullOrWhiteSpace(fileName))
            {
                string fallback = Path.Combine(ImagesDirectory, fileName);
                if (File.Exists(fallback))
                    return fallback;
            }

            return null;
        }

        public static Image? TryLoadImageUnlocked(string? storedPath)
        {
            string? fullPath = ResolveImagePath(storedPath);
            if (string.IsNullOrWhiteSpace(fullPath))
                return null;

            try
            {
                byte[] bytes = File.ReadAllBytes(fullPath);
                var ms = new MemoryStream(bytes);
                return Image.FromStream(ms);
            }
            catch
            {
                return null;
            }
        }

        public static string? ReadImageAsBase64(string? storedPath)
        {
            string? fullPath = ResolveImagePath(storedPath);
            if (string.IsNullOrWhiteSpace(fullPath))
                return null;

            try
            {
                byte[] bytes = File.ReadAllBytes(fullPath);
                if (bytes.Length == 0 || bytes.Length > 8 * 1024 * 1024)
                    return null;
                return Convert.ToBase64String(bytes);
            }
            catch
            {
                return null;
            }
        }

        public static string? RestoreImageFromBase64(string? storedPath, string? base64Data)
        {
            if (string.IsNullOrWhiteSpace(storedPath) || string.IsNullOrWhiteSpace(base64Data))
                return storedPath;

            try
            {
                string fileName = Path.GetFileName(storedPath.Trim());
                if (string.IsNullOrWhiteSpace(fileName))
                    fileName = $"restored_{Guid.NewGuid().ToString("N")[..8]}.png";

                string destFullPath = Path.Combine(ImagesDirectory, fileName);
                byte[] bytes = Convert.FromBase64String(base64Data);
                File.WriteAllBytes(destFullPath, bytes);
                return Path.Combine(RelativePrefix, fileName);
            }
            catch
            {
                return storedPath;
            }
        }
    }
}
