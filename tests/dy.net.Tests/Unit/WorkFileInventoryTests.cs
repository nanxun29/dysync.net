using dy.net.model.dto;
using dy.net.model.entity;
using dy.net.utils;
using Newtonsoft.Json;
using Xunit;

namespace dy.net.Tests.Unit;

public class WorkFileInventoryTests
{
    [Fact]
    public void Refresh_RemoteStorage_KeepsRemotePathsWithoutLocalValidation()
    {
        var video = new DouyinVideo
        {
            StorageType = StorageType.OpenList,
            VideoSavePath = "/follow/作者/作品/abc.mp4",
            VideoCoverSavePath = "/follow/作者/作品/abc.jpg",
            DynamicVideos = JsonConvert.SerializeObject(new[]
            {
                new DouyinMergeVideoDto { Path = "/follow/作者/作品/abc_001.mp4" }
            }),
            FileSize = 2048,
            FileSizeStatus = "unresolved"
        };

        WorkFileInventory.Refresh(video);

        var saved = JsonConvert.DeserializeObject<List<string>>(video.SavedFiles);
        Assert.Contains("/follow/作者/作品/abc.mp4", saved);
        Assert.Contains("/follow/作者/作品/abc.jpg", saved);
        Assert.Contains("/follow/作者/作品/abc_001.mp4", saved);
        Assert.Equal(2048, video.FileSize);
        Assert.Equal("ok", video.FileSizeStatus);
    }

    [Fact]
    public void Refresh_RemoteStorage_IgnoresStaleWorkDirectoryManifestEntries()
    {
        var video = new DouyinVideo
        {
            StorageType = StorageType.OpenList,
            VideoSavePath = "/collect/work/abc.mp4",
            SavedFiles = JsonConvert.SerializeObject(new[]
            {
                "/collect/work",
                "/collect/work/abc.mp4",
                "/collect/work/abc_001.jpg"
            }),
            FileSizeStatus = "ok"
        };

        WorkFileInventory.Refresh(video);

        var saved = JsonConvert.DeserializeObject<List<string>>(video.SavedFiles);
        Assert.DoesNotContain("/collect/work", saved);
        Assert.Contains("/collect/work/abc.mp4", saved);
        Assert.Contains("/collect/work/abc_001.jpg", saved);
        Assert.Equal("ok", video.FileSizeStatus);
    }

    [Fact]
    public void Refresh_RemoteStorage_RejectsTraversalPath()
    {
        var video = new DouyinVideo
        {
            StorageType = StorageType.OpenList,
            VideoSavePath = "/collect/../secret.mp4",
            FileSizeStatus = "ok"
        };

        Assert.Throws<UserPathException>(() => WorkFileInventory.Refresh(video));
    }
}
