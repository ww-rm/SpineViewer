using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Spine;
using Spine.Utils;
using SpineViewer.Extensions;
using SpineViewer.Models;
using SpineViewer.Resources;
using SpineViewer.Services;
using SpineViewer.Utils;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Shell;

namespace SpineViewer.ViewModels.Assets.GitHub
{
    public partial class GitHubAssetsViewModel : AssetsViewModel<GitHubAssetsRepoViewModel, GitHubAssetsItemViewModel>
    {
        public const string GitHubUrlHost = "github.com";
        public const string GitHubRawUrlHost = "raw.githubusercontent.com";

        /// <summary>
        /// 文件保存路径
        /// </summary>
        public static readonly string GitHubAssetsFilePath = Path.Combine(App.DataDirectory, "githubassets.json");

        public static readonly string GitHubAssetsCacheDirectory = Path.Combine(AssetsCacheDirectory, "github");

        public static string GitHubAssetsDownloadDirectory => Path.Combine(AssetsDownloadDirectory, "github");

        public GitHubAssetsViewModel(MainWindowViewModel vmMain) : base(vmMain) { }

        /// <summary>
        /// 在浏览器中打开资源库或资源文件
        /// </summary>
        public RelayCommand<IList?> Cmd_OpenAssetsInBrowser => _cmd_OpenAssetsInBrowser ??= new(OpenAssetsInBrowser_Execute, CommandCanExecute.OnlyOne);
        private RelayCommand<IList?>? _cmd_OpenAssetsInBrowser;

        private void OpenAssetsInBrowser_Execute(IList? args)
        {
            if (!CommandCanExecute.OnlyOne(args)) return;

            var obj = (IBrowserOpenable)args[0]!;
            obj.OpenUrlInBroswer();
        }

        public RelayCommand<IList?> Cmd_CopyAssetsRepos => _cmd_CopyAssetsRepos ??= new(CopyAssetsRepos_Execute, CommandCanExecute.AtLeastOne);
        private RelayCommand<IList?>? _cmd_CopyAssetsRepos;

        private void CopyAssetsRepos_Execute(IList? args)
        {
            if (!CommandCanExecute.AtLeastOne(args)) return;

            var repos = args.Cast<GitHubAssetsRepoViewModel>().Select(v => v.RepoKey).ToArray();
            var content = string.Join(Environment.NewLine, repos);

            try
            {
                Clipboard.SetText(content);
                _logger.Info("{0} repos copied", repos.Length);
            }
            catch (Exception ex)
            {
                _logger.Debug(ex.ToString());
                _logger.Error("Failed to copy to clipboard, {0}", ex.Message);
            }
        }

        public override void LoadAssetsRepos()
        {
            _assetsRepos.Clear();
            if (JsonHelper.Deserialize<GitHubAssetsModel>(GitHubAssetsFilePath, out var assets, true))
            {
                foreach (var m in assets.GitHubAssetsRepos)
                {
                    _assetsRepos.Add(new(m));
                }
            }
        }

        public override void SaveAssetsRepos()
        {
            var m = new GitHubAssetsModel();

            foreach (var repo in _assetsRepos)
            {
                m.GitHubAssetsRepos.Add(repo.Model);
            }

            JsonHelper.Serialize(m, GitHubAssetsFilePath);
        }

        [ObservableProperty]
        private string? _addAssetsReposUserInput;

        protected override IReadOnlyList<GitHubAssetsRepoViewModel> AddAssetsRepos()
        {
            AddAssetsReposUserInput = null;
            if (!DialogService.ShowAddGitHubAssetsReposDialog(this))
                return [];

            if (string.IsNullOrWhiteSpace(AddAssetsReposUserInput))
                return [];

            var records = GetGitHubRepositoryRecords(AddAssetsReposUserInput);
            if (records.Count <= 0)
                return [];

            // 使用进度对话框前台添加, 仓库提交信息获取完整后才视作有效仓库
            var result = ProgressService.RunAsync(
                (pr, ct) => GetAssetsReposTask(records, pr, ct).Result,
                AppResource.Str_GetGitHubAssetsReposTitle
            );
            return result ?? [];
        }

        /// <summary>
        /// 验证并获取存在的 GitHub 仓库列表
        /// </summary>
        private async Task<List<GitHubAssetsRepoViewModel>> GetAssetsReposTask(List<GitHubRepositoryRecord> records, IProgressReporter reporter, CancellationToken ct)
        {
            int totalCount = records.Count;
            int success = 0;
            int error = 0;
            int ignored = 0;

            _vmMain.ProgressState = TaskbarItemProgressState.Normal;
            _vmMain.ProgressValue = 0;

            reporter.Total = totalCount;
            reporter.Done = 0;
            reporter.ProgressText = $"[0/{totalCount}]";

            var client = GitHubService.GetClient();
            List<GitHubAssetsRepoViewModel> repos = [];

            for (int i = 0; i < totalCount; i++)
            {
                if (ct.IsCancellationRequested) break;

                var r = records[i];
                reporter.ProgressText = $"[{i}/{totalCount}] {r}";

                try
                {
                    var @ref = r.Ref;
                    if (string.IsNullOrWhiteSpace(@ref))
                    {
                        var repoInfo = await client.Repository.Get(r.Owner, r.Repository);
                        @ref = repoInfo.DefaultBranch;
                    }

                    // 提前检查去重, 减少 API 调用
                    var isExisted = false;
                    if ((@ref.Length is 40 or 64) && @ref.All(char.IsAsciiHexDigit))
                    {
                        var tmpRepo = new GitHubAssetsRepoViewModel(r.Owner, r.Repository, @ref);
                        isExisted = _assetsRepos.Contains(tmpRepo);

                        if (isExisted)
                        {
                            _logger.Info("Ignore existed github repo '{0}", tmpRepo.RepoKey);
                            ignored++;
                        }
                    }

                    if (!isExisted)
                    { 
                        var commitInfo = await client.Repository.Commit.Get(r.Owner, r.Repository, @ref);
                        var sha = commitInfo.Sha;
                        repos.Add(new(r.Owner, r.Repository, sha));
                        success++;
                    }
                }
                catch (Exception ex)
                {
                    _logger.Debug(ex.ToString());
                    _logger.Error("Failed to get repository info '{0}', {1}", r, ex.Message);
                    error++;
                }

                reporter.Done = i + 1;
                reporter.ProgressText = $"[{i + 1}/{totalCount}] {r}";
                _vmMain.ProgressValue = (i + 1f) / totalCount;
            }
            _vmMain.ProgressState = TaskbarItemProgressState.None;

            var logMsg = $"Get {totalCount} GitHub repos: {success} successfully";
            if (error > 0) logMsg += $", {error} failed";
            if (ignored > 0) logMsg += $", {ignored} ignored";

            if (error > 0) _logger.Warn(logMsg);
            else _logger.Info(logMsg);

            client.LogRateLimit();

            return repos;
        }

        /// <summary>
        /// 用于匹配资源库输入每一行的正则表达式
        /// </summary>
        [GeneratedRegex(@"^(?<owner>[\w.-]+)/(?<repository>[\w.-]+)(?:@(?<ref>\S+))?$")]
        private static partial Regex GitHubRepositoryRecordRegex();

        /// <summary>
        /// 辅助记录类
        /// </summary>
        private record GitHubRepositoryRecord(string Owner, string Repository, string? Ref)
        {
            public override string ToString() => string.IsNullOrWhiteSpace(Ref) ? $"{Owner}/{Repository}" : $"{Owner}/{Repository}@{Ref}";
        }

        /// <summary>
        /// 解析并获取用户输入的多行资源库列表
        /// </summary>
        private static List<GitHubRepositoryRecord> GetGitHubRepositoryRecords(string lines)
        {
            List<GitHubRepositoryRecord> records = [];

            foreach (var line in lines.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Select(v => v.Trim()))
            {
                var match = GitHubRepositoryRecordRegex().Match(line);

                if (!match.Success)
                {
                    _logger.Info("Ignore input line: '{0}'", JsonSerializer.Serialize(line));
                    continue;
                }

                records.Add(new(
                    match.Groups["owner"].Value,
                    match.Groups["repository"].Value,
                    match.Groups["ref"].Success ? match.Groups["ref"].Value : null
                ));
            }

            return records;
        }

        protected override bool EditAssetsRepo(GitHubAssetsRepoViewModel repo)
        {
            var m = repo.Model;
            if (!DialogService.ShowEditGitHubAssetsRepoDialog(m))
                return false;

            repo.Model = m;
            return true;
        }

        /// <summary>
        /// 下载资源库或资源文件
        /// </summary>
        public RelayCommand<IList?> Cmd_DownloadAssets => _cmd_DownloadAssets ??= new(DownloadAssets_Execute, CommandCanExecute.AtLeastOne);
        private RelayCommand<IList?>? _cmd_DownloadAssets;

        private void DownloadAssets_Execute(IList? args)
        {
            if (!CommandCanExecute.AtLeastOne(args))
                return;

            var items = GetItems(args);
            if (items.Count <= 0)
                return;

            ProgressService.RunAsync(
                (pr, ct) => DownloadAssetsTask(items, pr, ct),
                AppResource.Str_DownloadGitHubAssetsTitle
            );

        }

        private void DownloadAssetsTask(List<GitHubAssetsItemViewModel> items, IProgressReporter reporter, CancellationToken ct)
        {
            int totalCount = items.Count;
            int success = 0;
            int error = 0;

            int totalFilesCount = totalCount; // 含 skel 在内的所有需要下载的文件数, 随下载过程动态计算
            int successFiles = 0;
            int errorFiles = 0;

            _vmMain.ProgressState = TaskbarItemProgressState.Normal;
            _vmMain.ProgressValue = 0;

            reporter.Total = totalCount;
            reporter.Done = 0;
            reporter.ProgressText = $"[0/{totalCount}]";
            for (int i = 0; i < totalCount; i++)
            {
                if (ct.IsCancellationRequested) break;

                var skelItem = items[i];
                var repo = skelItem.Repo;

                reporter.Done = i;
                _vmMain.ProgressValue = (float)i / totalCount;

                // 下载 skel 文件
                reporter.ProgressText = $"[{i + 1}/{totalCount}] {skelItem.FileName}";
                try
                {
                    DownloadService.DownloadAsync(skelItem.GitHubRawUrl, skelItem.LocalFullPath, ct).Wait(ct);
                    success++;
                    successFiles++;
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    // skel 下载失败则算整个项下载失败, 否则算部分成功, 不记录 error
                    error++;
                    errorFiles++;

                    _logger.Debug(ex.ToString());
                    _logger.Error("Failed to download skel file '{0}', {1}", skelItem.GitHubRawUrl, ex.Message);

                    continue;
                }

                // 查找 atlas 文件项
                var atlasRelativePath = SpineObject.GetPossibleAtlasPath(skelItem.RelativePath);
                if(!repo.AllItems.TryGetValue(atlasRelativePath, out var atlasItem))
                {
                    error++;
                    errorFiles++;

                    _logger.Warn("Atlas file '{0}' not found in '{1}'", atlasRelativePath, repo.RepoKey);
                    continue;
                }

                // 下载 atlas 文件
                reporter.ProgressText = $"[{i + 1}/{totalCount}] {skelItem.FileName} -> {atlasItem.FileName}";
                totalFilesCount++;
                try
                {
                    DownloadService.DownloadAsync(atlasItem.GitHubRawUrl, atlasItem.LocalFullPath, ct).Wait(ct);
                    successFiles++;
                }
                catch (TaskCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    errorFiles++;

                    _logger.Debug(ex.ToString());
                    _logger.Error("Failed to download atlas file '{0}', {1}", atlasItem.GitHubRawUrl, ex.Message);

                    continue;
                }

                // 解析 pages 文件名
                var pageFileNames = AtlasHelper.GetPageNames(atlasItem.LocalFullPath);
                if (pageFileNames.Count <= 0)
                {
                    _logger.Warn("No pages found in atlas '{0}'", atlasItem.LocalFullPath);
                    continue;
                }

                // 下载所有的 pages 文件
                foreach (var pageName in pageFileNames)
                {
                    var pageRelativePath = Path.Combine(Path.GetDirectoryName(atlasItem.RelativePath), pageName);
                    if(!repo.AllItems.TryGetValue(pageRelativePath, out var pageItem))
                    {
                        _logger.Warn("Page file '{0}' not found in '{1}'", pageRelativePath, repo.RepoKey);
                        continue;
                    }

                    reporter.ProgressText = $"[{i + 1}/{totalCount}] {skelItem.FileName} -> {pageItem.FileName}";
                    totalFilesCount++;
                    try
                    {
                        DownloadService.DownloadAsync(pageItem.GitHubRawUrl, pageItem.LocalFullPath, ct).Wait(ct);
                        successFiles++;
                    }
                    catch (TaskCanceledException)
                    {
                        break;
                    }
                    catch (Exception ex)
                    {
                        errorFiles++;

                        _logger.Debug(ex.ToString());
                        _logger.Error("Failed to download page file '{0}', {1}", pageItem.GitHubRawUrl, ex.Message);

                        continue;
                    }
                }
            }
            reporter.Done = totalCount;
            _vmMain.ProgressValue = 1;
            _vmMain.ProgressState = TaskbarItemProgressState.None;

            if (errorFiles > 0)
                _logger.Warn("{0}/{1} skel downloaded fully, {2}/{3} files downloaded successfully", success, totalCount, successFiles, totalFilesCount);
            else
                _logger.Info("{0} skel downloaded successfully", success);
        }
    }
}
