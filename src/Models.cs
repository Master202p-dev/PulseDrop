using System;
using System.Collections.Generic;
using System.IO;

namespace PulseDrop
{
    public static partial class AppInfo
    {
        public const string Name = "PulseDrop";
        public const string Author = "Master202p";
        public const string RepoOwner = "Master202p-dev";
        public const string RepoName = "PulseDrop";
        public const string SiteUrl = "https://master202p-dev.github.io/PulseDrop/";
        public const string RepoUrl = "https://github.com/Master202p-dev/PulseDrop";
        public const string ManifestUrl = "https://master202p-dev.github.io/PulseDrop/manifest.json";
    }

    public class AppSettings
    {
        public string Lang { get; set; }
        public string Theme { get; set; }
        public string DownloadDir { get; set; }
        public List<string> RecentDirs { get; set; }
        public string Quality { get; set; }
        public string Container { get; set; }
        public string AudioBitrate { get; set; }
        public string AudioLang { get; set; }
        public string FilenameTemplate { get; set; }
        public bool Subtitles { get; set; }
        public string SubtitleLangs { get; set; }
        public bool PlaylistMode { get; set; }
        public bool EmbedThumbnail { get; set; }
        public bool EmbedMetadata { get; set; }
        public bool SaveThumbnail { get; set; }
        public bool SponsorBlockRemove { get; set; }
        public string CookiesBrowser { get; set; }
        public string CustomArgs { get; set; }
        public bool ShowInstructionPopup { get; set; }
        public bool AutoOpenFolder { get; set; }
        public int MaxConcurrent { get; set; }
        public bool TelemetryEnabled { get; set; }
        public bool TelemetryPromptShown { get; set; }
        public string InstallId { get; set; }

        public AppSettings()
        {
            Lang = "ru";
            Theme = "dark";
            DownloadDir = GetDefaultDownloadDir();
            RecentDirs = new List<string>();
            Quality = "1080p";
            Container = "mp4";
            AudioBitrate = "320";
            AudioLang = "auto";
            FilenameTemplate = "%(title).150s [%(id)s].%(ext)s";
            Subtitles = false;
            SubtitleLangs = "ru,en,ru-orig";
            PlaylistMode = false;
            EmbedThumbnail = true;
            EmbedMetadata = true;
            SaveThumbnail = false;
            SponsorBlockRemove = false;
            CookiesBrowser = "none";
            CustomArgs = "";
            ShowInstructionPopup = true;
            AutoOpenFolder = false;
            MaxConcurrent = 3;
            TelemetryEnabled = false;
            TelemetryPromptShown = false;
            InstallId = "";
        }

        public static string GetDefaultDownloadDir()
        {
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string dl = Path.Combine(profile, "Downloads");
            if (Directory.Exists(dl)) return dl;
            string vids = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
            if (!string.IsNullOrEmpty(vids) && Directory.Exists(vids)) return vids;
            return profile;
        }
    }

    public class DownloadTask
    {
        public string Id { get; set; }
        public string Url { get; set; }
        public string Title { get; set; }
        public string Uploader { get; set; }
        public string Duration { get; set; }
        public string Thumbnail { get; set; }
        public string Quality { get; set; }
        public string Container { get; set; }
        public string AudioLang { get; set; }
        public string FormatId { get; set; }
        public bool IsAudio { get; set; }
        public bool Subtitles { get; set; }
        public bool PlaylistMode { get; set; }
        public bool EmbedThumbnail { get; set; }
        public bool EmbedMetadata { get; set; }
        public bool SaveThumbnail { get; set; }
        public bool SponsorBlockRemove { get; set; }
        public string TrimStart { get; set; }
        public string TrimEnd { get; set; }
        public string CookiesBrowser { get; set; }
        public string DownloadDir { get; set; }
        public string FilePath { get; set; }
        public string Status { get; set; }
        public string StatusText { get; set; }
        public double Progress { get; set; }
        public string Speed { get; set; }
        public string Eta { get; set; }
        public string SizeText { get; set; }
        public string DownloadedText { get; set; }
        public string Error { get; set; }
        public string CreatedAt { get; set; }
        public string FinishedAt { get; set; }

        public DownloadTask()
        {
            Id = Guid.NewGuid().ToString("N").Substring(0, 12);
            Url = "";
            Title = "";
            Uploader = "";
            Duration = "";
            Thumbnail = "";
            Quality = "1080p";
            Container = "mp4";
            AudioLang = "auto";
            FormatId = "";
            TrimStart = "";
            TrimEnd = "";
            CookiesBrowser = "none";
            DownloadDir = "";
            FilePath = "";
            Status = "queued";
            StatusText = "";
            Speed = "";
            Eta = "";
            SizeText = "";
            DownloadedText = "";
            Error = "";
            CreatedAt = DateTime.UtcNow.ToString("o");
            FinishedAt = "";
        }
    }

    public class VideoFormatInfo
    {
        public string FormatId { get; set; }
        public string Resolution { get; set; }
        public int Height { get; set; }
        public string Ext { get; set; }
        public string Fps { get; set; }
        public string SizeText { get; set; }
    }

    public class VideoInfo
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string Uploader { get; set; }
        public string Duration { get; set; }
        public string Thumbnail { get; set; }
        public string WebpageUrl { get; set; }
        public List<VideoFormatInfo> Formats { get; set; }

        public VideoInfo()
        {
            Id = "";
            Title = "";
            Uploader = "";
            Duration = "";
            Thumbnail = "";
            WebpageUrl = "";
            Formats = new List<VideoFormatInfo>();
        }
    }

    public class FeedEntry
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string Url { get; set; }
        public string Published { get; set; }
        public string Author { get; set; }
        public string Thumbnail { get; set; }
    }

    public class FeedItem
    {
        public string Id { get; set; }
        public string SourceUrl { get; set; }
        public string RssUrl { get; set; }
        public string Title { get; set; }
        public string UpdatedAt { get; set; }
        public string Error { get; set; }
        public List<FeedEntry> Entries { get; set; }

        public FeedItem()
        {
            Id = "";
            SourceUrl = "";
            RssUrl = "";
            Title = "";
            UpdatedAt = "";
            Error = "";
            Entries = new List<FeedEntry>();
        }
    }

    public class LogEntry
    {
        public string Time { get; set; }
        public string Level { get; set; }
        public string Message { get; set; }
    }

    public class ManifestFile
    {
        public string name { get; set; }
        public string sha256 { get; set; }
        public long size { get; set; }
        public string url { get; set; }
        public bool required { get; set; }
    }

    public class AppManifest
    {
        public string app { get; set; }
        public string version { get; set; }
        public string released { get; set; }
        public string siteUrl { get; set; }
        public string repoUrl { get; set; }
        public string installerUrl { get; set; }
        public long installerSize { get; set; }
        public string installerSha256 { get; set; }
        public string androidUrl { get; set; }
        public long androidSize { get; set; }
        public string androidSha256 { get; set; }
        public List<string> notes { get; set; }
        public List<string> notes_en { get; set; }
        public List<ManifestFile> files { get; set; }
        public List<string> obsoleteFiles { get; set; }
        public List<string> obsoletePatterns { get; set; }

        public AppManifest()
        {
            notes = new List<string>();
            notes_en = new List<string>();
            files = new List<ManifestFile>();
            obsoleteFiles = new List<string>();
            obsoletePatterns = new List<string>();
        }
    }
}
