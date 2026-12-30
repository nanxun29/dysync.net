using ClockSnowFlake;
using dy.net.model.dto;
using dy.net.model.entity;
using dy.net.repository;
using dy.net.utils;
using Serilog;
using SqlSugar;
using dy.net.storage;
using Newtonsoft.Json;
using MediaStorageType = dy.net.model.dto.StorageType;

namespace dy.net.service
{
    public class DouyinVideoService
    {
        private static readonly SemaphoreSlim ReplacementQueueGate = new(1, 1);

        private readonly ISqlSugarClient sqlSugarClient;

        private readonly DouyinVideoRepository _dyCollectVideoRepository;
        private readonly DouyinCookieRepository douyinCookieRepository;
        private readonly MediaStorageRouter _storageRouter;
        private readonly VideoTaskService _videoTasks;

        private readonly DouyinVideoStatisticsService videoStatisticsService;
        private static readonly SemaphoreSlim VideoMutationLock = new(1, 1);

        public DouyinVideoService(DouyinVideoRepository dyCollectVideoRepository, DouyinCookieRepository douyinCookieRepository, ISqlSugarClient sqlSugarClient, MediaStorageRouter storageRouter, VideoTaskService videoTasks, DouyinVideoStatisticsService videoStatisticsService = null)
        {
            _dyCollectVideoRepository = dyCollectVideoRepository;
            this.douyinCookieRepository = douyinCookieRepository;
            this.sqlSugarClient = sqlSugarClient;
            _storageRouter = storageRouter;
            _videoTasks = videoTasks;
            this.videoStatisticsService = videoStatisticsService;
        }

        public DouyinVideoService(DouyinVideoRepository videos, DouyinCookieRepository cookies,
            ISqlSugarClient db, DouyinVideoStatisticsService statistics)
            : this(videos, cookies, db, new MediaStorageRouter(new LocalMediaStorage(), null, null), null, statistics) { }

        public async Task<StorageRecordInventory> GetStorageInventoryAsync(MediaStorageType currentStorageType)
        {
            var records = await sqlSugarClient.Queryable<DouyinVideo>()
                .Select(x => new DouyinVideo { StorageType = x.StorageType, FileSize = x.FileSize })
                .ToListAsync();
            var local = records.Where(x => x.StorageType == MediaStorageType.Local).ToList();
            var webDav = records.Where(x => x.StorageType == MediaStorageType.WebDav).ToList();
            var openList = records.Where(x => x.StorageType == MediaStorageType.OpenList).ToList();
            var currentCount = currentStorageType switch
            {
                MediaStorageType.WebDav => webDav.Count,
                MediaStorageType.OpenList => openList.Count,
                _ => local.Count
            };
            return new StorageRecordInventory
            {
                CurrentStorageType = currentStorageType,
                TotalRecordCount = records.Count,
                LocalRecordCount = local.Count,
                WebDavRecordCount = webDav.Count,
                OpenListRecordCount = openList.Count,
                CurrentStorageRecordCount = currentCount,
                OtherStorageRecordCount = records.Count - currentCount,
                LocalDeclaredBytes = local.Sum(x => x.FileSize),
                WebDavDeclaredBytes = webDav.Sum(x => x.FileSize),
                OpenListDeclaredBytes = openList.Sum(x => x.FileSize)
            };
        }


        private Task ApplyStatisticChangesAsync(IEnumerable<DouyinVideo> before, IEnumerable<DouyinVideo> after) =>
            videoStatisticsService?.ApplyChangesAsync(before, after) ?? Task.CompletedTask;

        public Task<int> QueueAutomaticAudioExportsAsync(DouyinCollectCate category, IEnumerable<string> awemeIds)
            => AudioExportQueue.EnqueueAutomaticAsync(sqlSugarClient, category, awemeIds);

        public async Task<bool> DeleteById(string Id)
        {
            return await WithVideoMutationLockAsync(async () =>
            {
                var video = await _dyCollectVideoRepository.GetByIdAsync(Id);
                if (video == null)
                    return false;

                return await _dyCollectVideoRepository.UseTranAsync(async () =>
                {
                    if (!await _dyCollectVideoRepository.DeleteByIdAsync(Id))
                        throw new InvalidOperationException($"视频删除失败：{Id}");
                    await ApplyStatisticChangesAsync(new[] { video }, Array.Empty<DouyinVideo>());
                }, ex => Log.Error(ex, "删除视频及更新统计失败：VideoId={VideoId}", Id));
            });
        }

        public async Task<bool> BatchInsertOrUpdate(List<DouyinVideo> videos)
        {
            // 边界处理：传入列表为空直接返回成功
            if (videos == null || !videos.Any())
                return true;

            return await WithVideoMutationLockAsync(async () =>
            {
                // 1. 提取所有AwemeId（无需去重，用户保证无重复）
                videos = videos.GroupBy(v => v.AwemeId).Select(g => g.Last()).ToList();
                var allAwemeIds = videos.Select(v => v.AwemeId).ToList();

            // 2. 查询数据库中已存在的视频记录（用于后续更新）
                var existingVideos = await _dyCollectVideoRepository
                    .Query(x => allAwemeIds.Contains(x.AwemeId))
                    .ToListAsync();
                var oldStatisticSnapshots = existingVideos.Select(CloneStatisticFields).ToList();

            // 3. 分拆数据集：不存在的（插入）、已存在的（更新）
                var existingAwemeIdSet = existingVideos.Select(v => v.AwemeId).ToHashSet();
                var videosToInsert = videos
                    .Where(v => !existingAwemeIdSet.Contains(v.AwemeId))
                    .ToList();
                var videosToUpdate = videos
                    .Where(v => existingAwemeIdSet.Contains(v.AwemeId))
                    .ToList();

            // 4. 事务包裹：确保插入/更新原子性
                var transaction = await _dyCollectVideoRepository.UseTranAsync(async () =>
                {
                    int insertedCount = 0;
                    int updatedCount = 0;

               // 5. 批量插入新记录
                    if (videosToInsert.Any())
                    {
                        insertedCount = await _dyCollectVideoRepository.InsertRangeAsync(videosToInsert);
                        if (insertedCount != videosToInsert.Count)
                            throw new InvalidOperationException($"视频批量新增数量不一致：期望 {videosToInsert.Count}，实际 {insertedCount}");
                    }

               // 6. 批量更新已存在记录（核心逻辑）
                    if (videosToUpdate.Any())
                    {
                   // 建立AwemeId与待更新数据的映射（O(1)匹配效率）
                        var updateMap = videosToUpdate.ToDictionary(v => v.AwemeId);

                   // 遍历已存在实体，赋值需要更新的字段
                   List<DouyinVideo> updates = new List<DouyinVideo>();
                   foreach (var existingVideo in existingVideos)
                   {
                       if (updateMap.TryGetValue(existingVideo.AwemeId, out var updateData))
                       {
                           // 保留原记录主键，并把实际主键回写给任务条目使用。
                           updateData.Id = existingVideo.Id;
                           existingVideo.VideoSavePath = updateData.VideoSavePath;
                           existingVideo.VideoCoverSavePath = updateData.VideoCoverSavePath;
                           existingVideo.ViedoType = updateData.ViedoType;
                           existingVideo.StorageType = updateData.StorageType;
                           existingVideo.FileSize = updateData.FileSize;
                           existingVideo.SavedFiles = updateData.SavedFiles;
                           existingVideo.FileSizeStatus = updateData.FileSizeStatus;
                           existingVideo.FileHash = updateData.FileHash;
                           existingVideo.Resolution = updateData.Resolution;
                           existingVideo.DynamicVideos = updateData.DynamicVideos;
                           existingVideo.OnlyImgOrOnlyMp3 = updateData.OnlyImgOrOnlyMp3;
                           existingVideo.IsMergeVideo = updateData.IsMergeVideo;
                           existingVideo.VideoTitle = updateData.VideoTitle;
                           existingVideo.VideoUrl = updateData.VideoUrl;
                           existingVideo.AuthorAvatar = updateData.AuthorAvatar;
                           existingVideo.CateId = updateData.CateId;
                           existingVideo.CateXId = updateData.CateXId;
                           existingVideo.CookieId = updateData.CookieId;
                           existingVideo.SyncTime = updateData.SyncTime;
                       }
                   }
                   // 批量更新数据库
                   updatedCount = await _dyCollectVideoRepository.UpdateRangeAsync(existingVideos);
               }

                    await ApplyStatisticChangesAsync(
                        oldStatisticSnapshots,
                        videosToInsert.Concat(existingVideos));
                }, ex =>
                {
                    Serilog.Log.Error(ex, "批量插入/更新抖音视频失败，AwemeIds：{AwemeIds}", string.Join(",", allAwemeIds));
                });
                return transaction;
            });
        }

        /// <summary>
        /// 普通同步已经把同一作品提交到远端存储后，安全清理不再被本地记录引用的旧文件。
        /// 数据库或远端主媒体未验证通过时不会删除任何本地文件。
        /// </summary>
        public async Task<int> CleanupSupersededLocalArtifactsAsync(DouyinVideo snapshot, string replacementPath)
        {
            if (snapshot == null || snapshot.StorageType != MediaStorageType.Local
                || string.IsNullOrWhiteSpace(snapshot.AwemeId) || string.IsNullOrWhiteSpace(replacementPath)) return 0;
            var current = await sqlSugarClient.Queryable<DouyinVideo>()
                .Where(x => x.AwemeId == snapshot.AwemeId).FirstAsync();
            if (current == null || !current.StorageType.IsRemote()
                || !string.Equals(current.VideoSavePath, replacementPath, StringComparison.Ordinal))
                throw new InvalidOperationException("新存储记录尚未提交，保留旧本地文件。");
            var remoteLength = await _storageRouter.Resolve(current.StorageType).GetLengthAsync(replacementPath);
            if (!remoteLength.HasValue || remoteLength.Value <= 0)
                throw new InvalidOperationException("新存储主媒体不存在或为空，保留旧本地文件。");

            var cookie = await sqlSugarClient.Queryable<DouyinCookie>().InSingleAsync(snapshot.CookieId);
            var roots = StorageMigrationPathPolicy.GetLocalRoots(cookie);
            if (roots.Count == 0) throw new InvalidOperationException("旧存储根目录不可用，保留旧本地文件。");
            var localVideos = await sqlSugarClient.Queryable<DouyinVideo>()
                .Where(x => x.StorageType == MediaStorageType.Local).ToListAsync();
            var deleted = 0;
            foreach (var candidate in BuildLocalCleanupCandidates(snapshot))
            {
                if (!File.Exists(candidate.Path)) continue;
                if (!SafeLocalMigrationFile.TryResolve(candidate.Path, roots, out var safePath, out var error))
                    throw new InvalidOperationException($"拒绝清理不安全旧路径 {candidate.Path}：{error}");
                if (IsLocalPathReferenced(candidate.Path, localVideos, snapshot.Id, candidate.Shared)) continue;
                File.Delete(safePath);
                deleted++;
            }
            DeleteEmptyParents(snapshot.VideoSavePath, roots);
            return deleted;
        }

        public async Task<int> RetryTaskItemLocalCleanupAsync(string taskId, string itemId)
        {
            var task = await sqlSugarClient.Queryable<VideoDownloadTask>().InSingleAsync(taskId)
                       ?? throw new KeyNotFoundException("任务不存在。");
            if (task.Type != VideoTaskType.Sync)
                throw new InvalidOperationException("仅普通同步任务支持重试旧本地文件清理。");
            var item = await sqlSugarClient.Queryable<VideoDownloadTaskItem>().InSingleAsync(itemId)
                       ?? throw new KeyNotFoundException("任务条目不存在。");
            if (item.TaskId != taskId || !VideoTaskService.CanRetryCleanup(item))
                throw new InvalidOperationException("该条目当前没有可重试的旧本地文件清理。");

            DouyinVideo replacement;
            try
            {
                replacement = JsonConvert.DeserializeObject<DouyinVideo>(item.RetrySnapshotJson);
            }
            catch (JsonException ex)
            {
                throw new InvalidOperationException("旧本地记录快照损坏，无法安全重试清理。", ex);
            }
            var snapshot = replacement?.SupersededStorageSnapshot;
            if (snapshot == null || snapshot.StorageType != MediaStorageType.Local)
                throw new InvalidOperationException("任务没有可验证的旧本地记录快照，拒绝清理。");
            var current = !string.IsNullOrWhiteSpace(item.VideoId)
                ? await sqlSugarClient.Queryable<DouyinVideo>().InSingleAsync(item.VideoId)
                : null;
            current ??= await sqlSugarClient.Queryable<DouyinVideo>()
                .Where(x => x.AwemeId == item.AwemeId).FirstAsync();
            if (current == null)
                throw new InvalidOperationException("当前视频记录不存在，拒绝清理旧文件。");

            try
            {
                var deleted = await CleanupSupersededLocalArtifactsAsync(snapshot, current.VideoSavePath);
                item.CleanupPending = false;
                item.CleanupError = null;
                item.WarningMessage = RemoveCleanupWarning(item.WarningMessage);
                item.Stage = string.IsNullOrWhiteSpace(item.WarningMessage)
                    ? VideoTaskItemStage.Succeeded
                    : VideoTaskItemStage.SucceededWithWarnings;
                item.UpdatedAt = DateTime.Now;
                await sqlSugarClient.Updateable(item).ExecuteCommandAsync();
                await _videoTasks.RefreshCountsAsync(taskId);
                return deleted;
            }
            catch (Exception ex)
            {
                var reason = ex.GetBaseException().Message;
                item.CleanupPending = true;
                item.CleanupError = reason;
                item.UpdatedAt = DateTime.Now;
                await sqlSugarClient.Updateable(item).ExecuteCommandAsync();
                await _videoTasks.RefreshCountsAsync(taskId);
                throw new InvalidOperationException($"旧本地文件清理仍失败：{reason}", ex);
            }
        }

        internal static string RemoveCleanupWarning(string warning)
        {
            if (string.IsNullOrWhiteSpace(warning)) return null;
            var failureIndex = warning.IndexOf("旧本地文件清理失败", StringComparison.Ordinal);
            if (failureIndex < 0) return warning.Trim();
            var start = warning.LastIndexOf("；已切换到", failureIndex, StringComparison.Ordinal);
            if (start >= 0) return warning[..start].Trim().TrimEnd('；');
            start = warning.LastIndexOf("已切换到", failureIndex, StringComparison.Ordinal);
            if (start == 0) return null;
            return warning[..failureIndex].Trim().TrimEnd('；', '，', ',');
        }

        private static List<LocalCleanupCandidate> BuildLocalCleanupCandidates(DouyinVideo snapshot)
        {
            var result = new List<LocalCleanupCandidate>
            {
                new(snapshot.VideoSavePath, false),
                new(snapshot.VideoCoverSavePath, snapshot.ViedoType is VideoTypeEnum.dy_mix or VideoTypeEnum.dy_series),
                new(snapshot.AuthorAvatar, true)
            };
            if (!string.IsNullOrWhiteSpace(snapshot.VideoSavePath))
            {
                var directory = Path.GetDirectoryName(snapshot.VideoSavePath);
                var basename = Path.GetFileNameWithoutExtension(snapshot.VideoSavePath);
                result.Add(new LocalCleanupCandidate(Path.Combine(directory ?? string.Empty, basename + ".nfo"), false));
                if (snapshot.ViedoType is VideoTypeEnum.dy_mix or VideoTypeEnum.dy_series)
                    result.Add(new LocalCleanupCandidate(Path.Combine(directory ?? string.Empty, "tvshow.nfo"), true));
            }
            if (!string.IsNullOrWhiteSpace(snapshot.DynamicVideos))
            {
                try
                {
                    foreach (var attachment in JsonConvert.DeserializeObject<List<DouyinMergeVideoDto>>(snapshot.DynamicVideos) ?? new())
                        result.Add(new LocalCleanupCandidate(attachment.Path, false));
                }
                catch (JsonException) { }
            }
            return result.Where(x => !string.IsNullOrWhiteSpace(x.Path)).DistinctBy(x => x.Path).ToList();
        }

        private static bool IsLocalPathReferenced(string path, IEnumerable<DouyinVideo> localVideos, string excludedVideoId, bool shared)
        {
            foreach (var video in localVideos.Where(x => x.Id != excludedVideoId))
            {
                if (path == video.VideoSavePath || path == video.VideoCoverSavePath || path == video.AuthorAvatar) return true;
                if (shared && !string.IsNullOrWhiteSpace(video.VideoSavePath)
                    && string.Equals(Path.GetDirectoryName(video.VideoSavePath), Path.GetDirectoryName(path), StringComparison.Ordinal)) return true;
                if (!string.IsNullOrWhiteSpace(video.DynamicVideos) && video.DynamicVideos.Contains(path, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private static void DeleteEmptyParents(string filePath, IReadOnlyList<string> roots)
        {
            if (string.IsNullOrWhiteSpace(filePath)) return;
            var directory = Path.GetDirectoryName(Path.GetFullPath(filePath));
            var root = roots.Where(x => SafeLocalMigrationFile.IsWithin(filePath, x))
                .OrderByDescending(x => x.Length).FirstOrDefault();
            while (!string.IsNullOrWhiteSpace(directory) && !string.Equals(directory, root, StringComparison.Ordinal)
                   && Directory.Exists(directory) && !Directory.EnumerateFileSystemEntries(directory).Any())
            {
                Directory.Delete(directory, false);
                directory = Path.GetDirectoryName(directory);
            }
        }

        private sealed record LocalCleanupCandidate(string Path, bool Shared);

        public async Task<bool> UpdateOne(DouyinVideo video)
        {
            if (video == null)
                return false;

            return await WithVideoMutationLockAsync(async () =>
            {
                var oldVideo = await _dyCollectVideoRepository.GetByIdAsync(video.Id);
                if (oldVideo == null)
                    return false;

                return await _dyCollectVideoRepository.UseTranAsync(async () =>
                {
                    // MySQL 对“值未变化”的 UPDATE 可能返回 0，不能据此判断事务失败。
                    await _dyCollectVideoRepository.UpdateAsync(video);
                    await ApplyStatisticChangesAsync(new[] { oldVideo }, new[] { video });
                }, ex => Log.Error(ex, "更新视频及统计失败：VideoId={VideoId}", video.Id));
            });
        }

        public async Task<VideoStaticsDto> GetStatics()
        {
            return await videoStatisticsService.GetStaticsAsync();
        }

        public async Task<(List<VideoStaticsItemDto> list, int totalCount, long maxCount)> GetAuthorStaticsPagedAsync(
            int pageIndex,
            int pageSize,
            bool descending = true)
        {
            pageIndex = Math.Max(1, pageIndex);
            pageSize = Math.Clamp(pageSize, 10, 100);
            var (list, totalCount) = await videoStatisticsService.GetAuthorsPagedAsync(pageIndex, pageSize, descending: descending);
            var maxCount = await videoStatisticsService.GetMaximumAuthorCountAsync();
            return (list, totalCount, maxCount);
        }

        public async Task<(List<VideoStaticsItemDto> list, int totalCount)> SearchAuthorOptionsAsync(
            string keyword,
            int take = 10)
        {
            take = Math.Clamp(take, 1, 10);
            return await videoStatisticsService.GetAuthorsPagedAsync(1, take, keyword?.Trim());
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="awemeId"></param>
        /// <returns></returns>
        public async Task<DouyinVideo> GetByAwemeId(string awemeId)
        {
            return await _dyCollectVideoRepository.GetFirstAsync(x => x.AwemeId == awemeId);
        }

        internal async Task<List<DouyinVideo>> GetByAwemeIds(IEnumerable<string> awemeIds)
        {
            var ids = awemeIds?
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct()
                .ToList() ?? new List<string>();

            if (!ids.Any())
            {
                return new List<DouyinVideo>();
            }

            return await _dyCollectVideoRepository.GetListAsync(x => ids.Contains(x.AwemeId));
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="dto"></param>
        /// <returns></returns>
        public async Task<(List<DouyinVideo> list, int totalCount)> GetPagedAsync(DouyinVideoPageRequestDto dto)
        {
            return await _dyCollectVideoRepository.GetPagedAsync(dto);
        }

        public async Task<(List<DouyinVideo> list, int totalCount)> GetAuthorVideosPagedAsync(
            string authorId,
            string authorName,
            int pageIndex,
            int pageSize,
            string title = null,
            string tag1 = null)
        {
            pageIndex = Math.Max(1, pageIndex);
            pageSize = Math.Clamp(pageSize, 1, 100);
            return await _dyCollectVideoRepository.GetAuthorVideosPagedAsync(
                authorId, authorName, pageIndex, pageSize, title, tag1);
        }

        public async Task<List<AuthorVideoTagDto>> GetAuthorVideoTagsAsync(string authorId, string authorName)
        {
            return await _dyCollectVideoRepository.GetAuthorVideoTagsAsync(authorId, authorName);
        }

        public async Task<List<DouyinVideo>> GetAllAsync()
        {
            return await _dyCollectVideoRepository.GetAllAsync();
        }

        /// <summary>
        /// 「我的抖音」信息流
        /// </summary>
        public async Task<(List<DouyinFeedItemDto> list, int totalCount)> GetFeedAsync(DouyinFeedRequestDto dto)
        {
            dto ??= new DouyinFeedRequestDto();
            dto.PageIndex = Math.Max(1, dto.PageIndex);
            dto.PageSize = Math.Clamp(dto.PageSize, 1, 60);
            dto.Keyword = dto.Keyword?.Trim();

            var (videos, totalCount) = await _dyCollectVideoRepository.GetFeedPagedAsync(dto);
            var list = videos.Select(video =>
            {
                var type = DouyinFeedTypes.FromVideoType(video.ViedoType);
                return new DouyinFeedItemDto
                {
                    Id = video.Id,
                    Title = video.VideoTitle,
                    Author = video.Author,
                    AuthorId = video.AuthorId,
                    Type = type,
                    TypeName = DouyinFeedTypes.GetName(type),
                    CreateTime = video.CreateTime,
                    SyncTime = video.SyncTime,
                    Resolution = video.Resolution,
                    FileSize = video.FileSize,
                    IsImagePost = video.IsMergeVideo == 1
                };
            }).ToList();
            return (list, totalCount);
        }

        /// <summary>
        /// 「我的抖音」页头部的账号列表和各分类数量
        /// </summary>
        public async Task<DouyinFeedSummaryDto> GetFeedSummaryAsync(string cookieId, string authorId = null)
        {
            var counts = await _dyCollectVideoRepository.GetFeedTypeCountsAsync(cookieId, authorId);
            int Count(string type) => counts
                .Where(x => DouyinFeedTypes.FromVideoType(x.Key) == type)
                .Sum(x => x.Value);

            var cookies = await douyinCookieRepository.GetAllAsync();
            return new DouyinFeedSummaryDto
            {
                Accounts = cookies
                    .Select(x => new DouyinFeedAccountDto { Id = x.Id, Name = x.UserName })
                    .ToList(),
                Total = counts.Values.Sum(),
                Favorite = Count(DouyinFeedTypes.Favorite),
                Collect = Count(DouyinFeedTypes.Collect),
                Follow = Count(DouyinFeedTypes.Follow),
                Mix = Count(DouyinFeedTypes.Mix),
                Series = Count(DouyinFeedTypes.Series),
                Authors = await _dyCollectVideoRepository.GetFeedAuthorCountAsync(cookieId)
            };
        }

        /// <summary>
        /// 「我的抖音」博主列表：每个博主本地有多少个可播放的视频
        /// </summary>
        public async Task<(List<DouyinFeedAuthorDto> list, int totalCount)> GetFeedAuthorsAsync(DouyinFeedAuthorRequestDto dto)
        {
            dto ??= new DouyinFeedAuthorRequestDto();
            dto.PageIndex = Math.Max(1, dto.PageIndex);
            dto.PageSize = Math.Clamp(dto.PageSize, 1, 60);

            IEnumerable<DouyinFeedAuthorDto> authors = await _dyCollectVideoRepository.GetFeedAuthorsAsync(dto.CookieId);

            var keyword = dto.Keyword?.Trim();
            if (!string.IsNullOrEmpty(keyword))
            {
                authors = authors.Where(x =>
                    x.Name != null && x.Name.Contains(keyword, StringComparison.OrdinalIgnoreCase));
            }

            switch ((dto.Order ?? string.Empty).ToLowerInvariant())
            {
                case "latest":
                    authors = authors.OrderByDescending(x => x.LatestSyncTime).ThenBy(x => x.AuthorId, StringComparer.Ordinal);
                    break;
                case "name":
                    authors = authors.OrderBy(x => x.Name ?? string.Empty, StringComparer.CurrentCulture).ThenBy(x => x.AuthorId, StringComparer.Ordinal);
                    break;
                default:
                    authors = authors.OrderByDescending(x => x.Count).ThenBy(x => x.AuthorId, StringComparer.Ordinal);
                    break;
            }

            var all = authors.ToList();
            var page = all.Skip((dto.PageIndex - 1) * dto.PageSize).Take(dto.PageSize).ToList();
            return (page, all.Count);
        }

        /// <summary>
        /// 关注的博主的视频如果配置为视频标题作为文件名，生成文件名
        /// </summary>
        /// <param name="AuthorId"></param>
        /// <param name="ViedoNameSimplify"></param>
        /// <returns></returns>
        public (string, string) GetUperLastViedoFileName(string AuthorId, string ViedoNameSimplify)
        {

            return _dyCollectVideoRepository.GetUperLastViedoFileName(AuthorId, ViedoNameSimplify);
        }

        /// <summary>
        /// 根据ID获取视频信息
        /// </summary>
        /// <param name="id"></param>
        /// <returns></returns>
        public async Task<DouyinVideo> GetById(string id)
        {
            return await _dyCollectVideoRepository.GetByIdAsync(id);
        }

        /// <summary>
        /// 重新下载选中的视频
        /// </summary>
        /// <param name="dto">重新下载请求DTO（包含待处理视频ID列表）</param>
        /// <returns>是否执行成功（true=流程执行完成，false=无有效数据或执行失败）</returns>
        /// <exception cref="ArgumentNullException">DTO或ID列表为空时抛出</exception>
        /// <exception cref="IOException">文件操作失败时抛出（可根据业务调整处理方式）</exception>
        public async Task<bool> ReDownloadViedoAsync(ReDownViedoDto dto, bool forever = false)
        {
            await ReplacementQueueGate.WaitAsync();
            try { return await EnqueueReplacementAsync(dto, forever); }
            finally { ReplacementQueueGate.Release(); }
        }

        private async Task<bool> EnqueueReplacementAsync(ReDownViedoDto dto, bool forever)
        {
            // 1. 严格参数校验（避免无效流程）
            if (dto == null)
                throw new ArgumentNullException(nameof(dto), "重新下载请求DTO不能为空");
            if (dto.Ids == null || !dto.Ids.Any())
            {
                Serilog.Log.Error("重新下载视频失败：待处理视频ID列表为空");
                return false;
            }

            // 2. 查询有效视频记录（去重+非空校验，避免无效处理）
            var videoIds = dto.Ids.Distinct().ToList(); // 去重，减少数据库查询和操作
            var videos = await _dyCollectVideoRepository.GetByIds(videoIds);
            if (videos == null || !videos.Any())
            {
                Serilog.Log.Information("未查询到有效视频记录：Ids={0}", string.Join(",", videoIds));
                return false;
            }

            // Permanent deletion is an explicit, separate operation. A normal re-download never removes
            // the database row or old media first; VideoRedownloadWorker replaces the main file atomically.
            if (forever)
            {
                foreach (var video in videos)
                {
                    try
                    {
                        var storage = _storageRouter.Resolve(video.StorageType);
                        if (video.StorageType.IsRemote())
                            await StorageArtifactCleaner.DeleteWebDavArtifactsAsync(storage, video);
                        else
                        {
                            if (!string.IsNullOrWhiteSpace(video.VideoSavePath)) await storage.DeleteAsync(video.VideoSavePath);
                            if (!string.IsNullOrWhiteSpace(video.VideoCoverSavePath)) await storage.DeleteAsync(video.VideoCoverSavePath);
                        }
                        if (!await _dyCollectVideoRepository.DeleteByIdAsync(video.Id)) return false;
                    }
                    catch (Exception ex)
                    {
                        Serilog.Log.Error(ex, "永久删除视频失败，数据库记录已保留：{VideoId}", video.Id);
                        return false;
                    }
                }
                return true;
            }

            // 3. 构建重新下载记录（提前准备数据，避免事务内耗时操作）
            var reDownList = new List<DouyinReDownload>();
            var activeJobs = await sqlSugarClient.Queryable<DouyinReDownload>().Where(x => x.Status == 0).ToListAsync();
            var activeTasks = await sqlSugarClient.Queryable<VideoDownloadTask>()
                .Where(x => x.Status == VideoTaskStatus.Queued || x.Status == VideoTaskStatus.Running
                    || x.Status == VideoTaskStatus.WaitingForStorage || x.Status == VideoTaskStatus.WaitingForSource
                    || x.Status == VideoTaskStatus.Paused || x.Status == VideoTaskStatus.Interrupted).ToListAsync();
            var activeTaskIds = activeTasks.Select(x => x.Id).ToHashSet();
            var pendingRecordIds = activeJobs.Where(x => string.IsNullOrWhiteSpace(x.TaskId) || activeTaskIds.Contains(x.TaskId))
                .Select(x => x.VideoRecordId).ToHashSet();
            var config = await sqlSugarClient.Queryable<AppConfig>().FirstAsync();

            foreach (var video in videos)
            {
                if (pendingRecordIds.Contains(video.Id)) continue;
                // 跳过无保存路径的视频（避免创建无效任务）
                if (string.IsNullOrWhiteSpace(video.VideoSavePath))
                {
                    Serilog.Log.Debug("视频无保存路径，跳过重新下载：VideoId={0}", video.Id);
                    continue;
                }

                // 构建重新下载记录
                reDownList.Add(new DouyinReDownload
                {
                    Id = Guid.NewGuid().ToString("N"),
                    CreateTime = DateTime.UtcNow, // 统一使用UTC时间，避免时区问题
                    Status = 0, // 0=待下载（建议用枚举替代魔法值）
                    SavePath = video.VideoSavePath,
                    ViedoId = video.AwemeId,
                    CookieId = video.CookieId,
                    VideoRecordId = video.Id,
                    UpdateTime = DateTime.UtcNow,
                    OriginalVideoJson = JsonConvert.SerializeObject(video),
                    ReplacementConfigJson = JsonConvert.SerializeObject(config ?? new AppConfig())
                });
            }

            // 无有效重新下载记录时直接返回
            if (!reDownList.Any())
            {
                Serilog.Log.Debug("无有效重新下载记录需要创建：VideoIds={0}", string.Join(",", videoIds));
                return videos.Any(x => pendingRecordIds.Contains(x.Id));
            }

            try
            {
                var videosById = videos.ToDictionary(x => x.Id);
                var groups = reDownList.GroupBy(x => videosById[x.VideoRecordId].StorageType).ToList();
                var transaction = await WithVideoMutationLockAsync(() => sqlSugarClient.Ado.UseTranAsync(async () =>
                {
                    foreach (var group in groups)
                    {
                        var jobs = group.ToList();
                        var storageLabel = group.Key switch
                        {
                            MediaStorageType.WebDav => "WebDAV",
                            MediaStorageType.OpenList => "OpenList",
                            _ => "本地"
                        };
                        var title = groups.Count == 1
                            ? $"重新替换作品（{jobs.Count} 条）"
                            : $"重新替换作品 · {storageLabel}（{jobs.Count} 条）";
                        if (_videoTasks != null)
                        {
                            var task = await _videoTasks.CreateTaskAsync(VideoTaskType.Redownload,
                                VideoTaskTrigger.UserAction, title, storageType: group.Key);
                            foreach (var job in jobs)
                            {
                                var video = videosById[job.VideoRecordId];
                                var item = await _videoTasks.AddItemAsync(task.Id, video.AwemeId, video.CookieId, null,
                                    video.ViedoType, video.VideoTitle, video.Author, video.VideoSavePath,
                                    new[] { video.VideoUrl }, video, video.FileSize);
                                job.TaskId = task.Id;
                                job.TaskItemId = item.Id;
                            }
                        }
                        if (await sqlSugarClient.Insertable(jobs).ExecuteCommandAsync() != jobs.Count)
                            throw new InvalidOperationException($"{storageLabel}重新下载队列写入不完整。");
                    }
                    if (!forever)
                    {
                        var categoryIds = videos.Select(x => x.CateId).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList();
                        var accountIds = videos.Where(x => x.ViedoType is VideoTypeEnum.dy_collects or VideoTypeEnum.dy_custom_collect)
                            .Select(x => x.CookieId).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList();
                        if (accountIds.Count > 0)
                        {
                            var customIds = await sqlSugarClient.Queryable<DouyinCollectCate>()
                                .Where(x => accountIds.Contains(x.CookieId) && x.CateType == VideoTypeEnum.dy_custom_collect && x.Sync)
                                .Select(x => x.Id).ToListAsync();
                            categoryIds.AddRange(customIds);
                        }
                        await new DouyinCollectCateRepository(sqlSugarClient).RestartSyncScanAsync(categoryIds.Distinct().ToList());
                    }
                }));
                if (!transaction.IsSuccess)
                    throw new InvalidOperationException("创建重新下载任务失败：" + transaction.ErrorMessage,
                        transaction.ErrorException);

                //var CookieIds = reDownList.Select(x => x.CookieId).Distinct();
                //foreach (var ck in CookieIds)
                //{
                //    var cookie = douyinCookieRepository.GetById(ck);
                //    if (cookie == null)
                //        continue;
                //    var viedoTypes = videos.Where(x => x.CookieId == ck).Select(x => x.ViedoType).Distinct();

                //    //if (viedoTypes != null && viedoTypes.Any())
                //    //{
                //    //    foreach (VideoTypeEnum item in viedoTypes)
                //    //    {
                //    //        switch (item)
                //    //        {
                //    //            case VideoTypeEnum.dy_favorite:
                //    //                cookie.FavHasSyncd = 0;
                //    //                break;
                //    //            case VideoTypeEnum.dy_collects:
                //    //                cookie.CollHasSyncd = 0;
                //    //                break;
                //    //            case VideoTypeEnum.dy_follows:
                //    //                cookie.UperSyncd = 0;
                //    //                break;
                //    //            case VideoTypeEnum.ImageVideo:
                //    //                break;
                //    //            default:
                //    //                break;
                //    //        }
                //    //    }
                //    //}
                //    await douyinCookieRepository.UpdateAsync(cookie);

                //}
                Serilog.Log.Debug("安全重新下载任务已创建：{0} 条；旧记录和旧文件会保留到新主媒体完整写入。", reDownList.Count);
                return true;
            }
            catch (Exception ex)
            {
                Serilog.Log.Error(ex, "重新下载视频执行失败：Ids={0}", string.Join(",", videoIds));
                return false;
            }
        }



        public async Task<List<DouyinVideoTopDto>> GetLastSyncTop(int top = 5)
        {
            return await _dyCollectVideoRepository.GetTopsOrderBySyncTime(top);
        }
        /// <summary>
        /// 
        /// </summary>
        /// <returns></returns>
        public async Task<List<VideoChartItemDto>> GetChartData(int day = 7)
        {

            var end = DateTime.Today.AddDays(1);
            var start = end.AddDays(-day);
            var list = await sqlSugarClient.Queryable<DouyinVideo>()
                .Where(x => x.SyncTime >= start && x.SyncTime < end)
                .Select(x => new { x.SyncTime, x.ViedoType, x.FileHash })
                .ToListAsync();

            var resultData = list.GroupBy(x => x.SyncTime.ToString("yyyyMMdd")).Select(g => new VideoChartItemDto
            {
                Date = g.Key,
                Collect = g.Count(x => x.ViedoType == VideoTypeEnum.dy_collects || x.ViedoType == VideoTypeEnum.dy_custom_collect),
                Favorite = g.Count(x => x.ViedoType == VideoTypeEnum.dy_favorite),
                Follow = g.Count(x => x.ViedoType == VideoTypeEnum.dy_follows),
                Graphic = g.Count(x => string.IsNullOrEmpty(x.FileHash)),
                Mix = g.Count(x => x.ViedoType == VideoTypeEnum.dy_mix),
                Series = g.Count(x => x.ViedoType == VideoTypeEnum.dy_series),
            }).OrderBy(x=>x.Date)
              .ToList();
            return resultData;
        }

        public Task<bool> IsStatisticsReadyAsync() => videoStatisticsService.IsCategorySizeReadyAsync();

        public Task<bool> RebuildStatisticsAsync() => WithVideoMutationLockAsync(async () =>
        {
            await videoStatisticsService.RebuildAsync();
            return true;
        });

        public async Task<object> GetTagBubbles(int days = 0)
        {
            if (days != 0 && days != 7 && days != 30)
                throw new ArgumentOutOfRangeException(nameof(days));
            if (days == 0)
                return await videoStatisticsService.GetAllTagBubblesAsync();
            var end = DateTime.Today.AddDays(1);
            var start = end.AddDays(-days);
            var rows = await sqlSugarClient.Queryable<DouyinVideo>()
                .Where(v => v.SyncTime >= start && v.SyncTime < end && v.Tag1 != null && v.Tag1 != "")
                .GroupBy(v => v.Tag1)
                .Select(v => new
                {
                    v.Tag1,
                    Count = SqlFunc.AggregateCount(v.Id),
                    Bytes = SqlFunc.AggregateSum(v.FileSize)
                }).ToListAsync();

            return rows.Where(v => !string.IsNullOrWhiteSpace(v.Tag1))
                .GroupBy(v => v.Tag1.Trim())
                .Select(g => new { name = g.Key, count = g.Sum(v => v.Count), bytes = g.Sum(v => v.Bytes) })
                .OrderByDescending(t => t.bytes).ThenBy(t => t.name).ToList();
        }

        /// <summary>
        /// 删除无效记录（记录存在，用户手动把目录下的视频删了的情况，视频记录依然存在）
        /// </summary>
        /// <returns></returns>
        public async Task<List<DeleteInvalidVideoDto>> DeleteInvalidVideo()
        {
            var videos = await _dyCollectVideoRepository.GetAllAsync();
            List<DeleteInvalidVideoDto> vList = new List<DeleteInvalidVideoDto>();

            List<string> douyinVideoIds = new List<string>();
            List<DouyinVideo> videosToDelete = new List<DouyinVideo>();
            foreach (var v in videos)
            {
                if (v.OnlyImgOrOnlyMp3 && string.IsNullOrWhiteSpace(v.VideoSavePath)) continue;
                if (!await _storageRouter.Resolve(v.StorageType).ExistsAsync(v.VideoSavePath))
                {
                    douyinVideoIds.Add(v.Id);
                    videosToDelete.Add(v);
                    vList.Add(new DeleteInvalidVideoDto { AwId = v.AwemeId, Title = v.VideoTitle, Path = v.VideoSavePath });
                }
            }

            if (douyinVideoIds.Any())
            {
                await WithVideoMutationLockAsync(() =>
                    _dyCollectVideoRepository.UseTranAsync(async () =>
                    {
                        var deletedCount = await _dyCollectVideoRepository.DeleteByIdsAsync(douyinVideoIds);
                        if (deletedCount != videosToDelete.Count)
                            throw new InvalidOperationException($"无效视频删除数量不一致：期望 {videosToDelete.Count}，实际 {deletedCount}");
                        await ApplyStatisticChangesAsync(videosToDelete, Array.Empty<DouyinVideo>());
                    }, ex => Log.Error(ex, "删除无效视频及更新统计失败，数量={Count}", videosToDelete.Count)));
            }

            return vList;
        }

        /// <summary>
        /// 根据博主ID获取视频列表
        /// </summary>
        /// <param name="uperUid"></param>
        /// <returns></returns>
        internal async Task<List<DouyinVideo>> GetByAuthorId(string uperUid)
        {
            return await _dyCollectVideoRepository.GetListAsync(x => x.DyUserId == uperUid);
        }


        internal async Task<int> AddDeleteVideo(List<DouyinVideo> videos)
        {
            var awemeIds = videos.Select(x => x.AwemeId).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList();
            var existing = await sqlSugarClient.Queryable<DouyinVideoDelete>()
                .Where(x => awemeIds.Contains(x.ViedoId)).Select(x => x.ViedoId).ToListAsync();
            var deletes = videos.Where(video => !existing.Contains(video.AwemeId)).Select(video => new DouyinVideoDelete
            {
                ViedoId = video.AwemeId,
                VideoTitle = video.VideoTitle,
                VideoSavePath = video.VideoSavePath,
                Id = IdGener.GetLong().ToString(),
                DeleteTime = DateTime.Now,
                CookieId = video.CookieId,
                VideoType = video.ViedoType,
                AuthorId = video.AuthorId,
                Author = video.Author,
                VideoUrl = video.VideoUrl,
                RestoreSnapshotJson = JsonConvert.SerializeObject(video)
            })?.ToList();

            if (deletes.Count > 0) await sqlSugarClient.Insertable<DouyinVideoDelete>(deletes).ExecuteCommandAsync();
            return existing.Distinct().Count() + deletes.Count;
        }

        /// <summary>
        /// 彻底删除视频
        /// </summary>
        /// <param name="Ids"></param>
        /// <returns></returns>
        public async Task<bool> RealDeleteVideos(List<string> Ids)
        {
            if (Ids == null || !Ids.Any())
                return false;
            var videos = await _dyCollectVideoRepository.GetListAsync(x => Ids.Contains(x.Id));

            if (videos != null && videos.Count > 0)
            {
                if (videos.Count <= 30)
                {
                    var deletes = await AddDeleteVideo(videos);
                    if (deletes < videos.Select(x => x.AwemeId).Distinct().Count())
                    {
                        Serilog.Log.Error("写入永久排除记录失败，已停止删除媒体");
                        return false;
                    }
                    var result = await ReDownloadViedoAsync(new ReDownViedoDto { Ids = videos.Select(x => x.Id)?.ToList() }, true);
                    if (result)
                    {

                        Serilog.Log.Information($"批量永久删除博主{videos.FirstOrDefault()?.Author}，共{deletes}条记录");
                        return true;
                    }
                    else
                    {
                        Serilog.Log.Error($"批量删除{videos.FirstOrDefault()?.Author}视频失败");
                        return false;
                    }
                }
                else
                {
                    Task.Run(async () =>
                    {
                        var deletes = await AddDeleteVideo(videos);
                        if (deletes < videos.Select(x => x.AwemeId).Distinct().Count())
                        {
                            Serilog.Log.Error("写入永久排除记录失败，已停止后台删除媒体");
                            return;
                        }
                        var result = await ReDownloadViedoAsync(new ReDownViedoDto { Ids = videos.Select(x => x.Id)?.ToList() }, true);
                        if (result)
                        {

                            Serilog.Log.Information($"批量永久删除博主{videos.FirstOrDefault()?.Author}，{deletes}条记录");
                        }
                        else
                        {
                            Serilog.Log.Error($"批量删除{videos.FirstOrDefault()?.Author}视频失败");
                        }
                    });
                    return true;
                }
            }
            else
            {
                Serilog.Log.Error($"没有查询到可删除的视频");
                return false;
            }

        }

        /// <summary>
        /// 
        /// </summary>
        /// <returns></returns>
        public async Task<bool> HandOldFolderVideos()
        {
            var list = await _dyCollectVideoRepository.GetListAsync(x => x.ViedoType == VideoTypeEnum.dy_favorite || x.ViedoType == VideoTypeEnum.dy_collects);
            var moves = new Dictionary<string, string>(WorkFileInventory.PathComparer);
            try
            {
                foreach (var video in list)
                {
                    if (string.IsNullOrWhiteSpace(video.VideoSavePath) || string.IsNullOrWhiteSpace(video.Tag1) || string.IsNullOrWhiteSpace(video.Author)) continue;
                    var oldPath = UserPathGuard.ValidateFile(video.VideoSavePath, "Video path", false);
                    var source = Path.GetDirectoryName(oldPath);
                    if (moves.ContainsKey(source)) continue;
                    var category = Directory.GetParent(source);
                    if (category == null || category.Name != video.Tag1 || !Directory.Exists(source)) continue;
                    var author = DouyinFileNameHelper.SanitizeLinuxFileName(video.Author, "", true);
                    if (string.IsNullOrWhiteSpace(author)) continue;
                    var target = UserPathGuard.ValidateDirectory(Path.Combine(category.Parent.FullName, author, Path.GetFileName(source)), "Target directory", false);
                    if (WorkFileInventory.PathComparer.Equals(source, target) || Directory.Exists(target)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    Directory.Move(source, target);
                    moves.Add(source, target);
                }
                // A moved directory may be referenced by several records: update every one of them.
                foreach (var video in list)
                {
                    string Map(string path)
                    {
                        if (string.IsNullOrWhiteSpace(path)) return path;
                        var full = Path.GetFullPath(path);
                        foreach (var move in moves)
                            if (UserPathGuard.IsUnder(full, move.Key))
                                return Path.Combine(move.Value, Path.GetRelativePath(move.Key, full));
                        return path;
                    }
                    var changed = Map(video.VideoSavePath) != video.VideoSavePath;
                    video.VideoSavePath = Map(video.VideoSavePath);
                    video.VideoCoverSavePath = Map(video.VideoCoverSavePath);
                    if (!string.IsNullOrWhiteSpace(video.SavedFiles))
                        video.SavedFiles = Newtonsoft.Json.JsonConvert.SerializeObject(Newtonsoft.Json.JsonConvert.DeserializeObject<List<string>>(video.SavedFiles).Select(Map));
                    if (!string.IsNullOrWhiteSpace(video.DynamicVideos))
                    {
                        var clips = Newtonsoft.Json.JsonConvert.DeserializeObject<List<DouyinMergeVideoDto>>(video.DynamicVideos);
                        foreach (var clip in clips) clip.Path = Map(clip.Path);
                        video.DynamicVideos = Newtonsoft.Json.JsonConvert.SerializeObject(clips);
                    }
                    if (changed) WorkFileInventory.Refresh(video);
                }
                if (!list.Any() || await BatchInsertOrUpdate(list)) return true;
            }
            catch (Exception ex) { Log.Error(ex, "Old-folder migration failed"); }
            foreach (var move in moves.Reverse())
            {
                try { if (!Directory.Exists(move.Key) && Directory.Exists(move.Value)) Directory.Move(move.Value, move.Key); }
                catch (Exception ex) { Log.Error(ex, "Failed to restore directory {Source}", move.Key); }
            }
            return false;
        }

        private static DouyinVideo CloneStatisticFields(DouyinVideo video)
        {
            return new DouyinVideo
            {
                Id = video.Id,
                AuthorId = video.AuthorId,
                Author = video.Author,
                AuthorAvatarUrl = video.AuthorAvatarUrl,
                Tag1 = video.Tag1,
                ViedoType = video.ViedoType,
                IsMergeVideo = video.IsMergeVideo,
                FileSize = video.FileSize
            };
        }

        internal static async Task<T> WithVideoMutationLockAsync<T>(Func<Task<T>> action)
        {
            await VideoMutationLock.WaitAsync();
            try
            {
                return await action();
            }
            finally
            {
                VideoMutationLock.Release();
            }
        }

    }
}
