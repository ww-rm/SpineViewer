using CommunityToolkit.Mvvm.ComponentModel;
using NLog;
using SpineViewer.Extensions;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Media;

namespace SpineViewer.ViewModels.Assets
{
    /// <summary>
    /// 资源库模型 ViewModel
    /// </summary>
    public abstract class AssetsItemViewModel : ObservableObject, IExplorerOpenable
    {
        /// <summary>
        /// 预览图的缓存目录
        /// </summary>
        public static readonly string PreviewsCacheDirectory = Path.Combine(App.CacheDirectory, "previews");

        /// <summary>
        /// 缩略图文件名格式字符串, 需要一个参数
        /// </summary>
        private const string PreviewFileNameFormat = "{0}.webp";

        protected static readonly Logger _logger = LogManager.GetCurrentClassLogger();

        private readonly AssetsRepoViewModel _vmRepo;
        protected readonly string _relativePath;
        protected readonly string _fileName;

        public AssetsItemViewModel(AssetsRepoViewModel vmRepo, string relativePath)
        {
            _vmRepo = vmRepo;
            _relativePath = relativePath.Replace("/", "\\");
            _fileName = Path.GetFileName(_relativePath);
        }

        /// <summary>
        /// 相对资源库的相对路径
        /// </summary>
        public string RelativePath => _relativePath;

        /// <summary>
        /// 文件名
        /// </summary>
        public string FileName => _fileName;

        /// <summary>
        /// 本地存储完整路径
        /// </summary
        public string LocalFullPath => Path.Combine(_vmRepo.LocalDirectory, _relativePath);

        /// <summary>
        /// 文件所处本地目录
        /// </summary>
        public string LocalDirectory => Path.GetDirectoryName(LocalFullPath) ?? "";

        /// <summary>
        /// 预览图路径
        /// </summary>
        public string PreviewFilePath
        {
            get
            {
                // 如果文件不存在则按空文件计算哈希
                var content = File.Exists(LocalFullPath) ? File.ReadAllBytes(LocalFullPath) : [];
                var hash = Convert.ToHexString(SHA1.HashData(content)).ToLowerInvariant();
                return Path.Combine(
                    PreviewsCacheDirectory,
                    hash[..2],
                    hash[2..4],
                    string.Format(PreviewFileNameFormat, hash)
                );
            }
        }

        /// <summary>
        /// 预览图
        /// </summary>
        public ImageSource? PreviewImage
        {
            get
            {
                if (!File.Exists(PreviewFilePath))
                    return null;
                try
                {
                    return WpfExtension.LoadWebpWithAlpha(PreviewFilePath);
                }
                catch (DirectoryNotFoundException) 
                {
                    return null;
                }
                catch (Exception ex)
                {
                    _logger.Debug(ex.ToString());
                    _logger.Warn("Failed to load preview image for {0}, {1}", LocalFullPath, ex.Message);
                    return null;
                }
            }
        }

        #region IExplorerOpenable

        string IExplorerOpenable.OpenInExplorerDirectory => LocalDirectory;

        #endregion
    }
}
