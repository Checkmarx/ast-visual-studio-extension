using ast_visual_studio_extension.CxExtension.CxAssist.Core;
using System;
using System.IO;
using Xunit;

namespace ast_visual_studio_extension_tests.cx_unit_tests.cx_realtime_tests.Utils
{
    public class RepoUrlResolverTests
    {
        [Theory]
        [InlineData("https://github.com/acme/repo.git", "https://github.com/acme/repo")]
        [InlineData("https://user:token@github.com/acme/repo.git", "https://github.com/acme/repo")]
        [InlineData("https://token@github.com/acme/repo/", "https://github.com/acme/repo")]
        [InlineData("git@github.com:acme/repo.git", "https://github.com/acme/repo")]
        [InlineData("ssh://git@github.com:22/acme/repo.git", "https://github.com/acme/repo")]
        [InlineData("https://git.example.com:8443/acme/repo.git", "https://git.example.com:8443/acme/repo")]
        [InlineData("  https://github.com/acme/repo  ", "https://github.com/acme/repo")]
        public void Sanitize_ConvertsToCredentialFreeHttps(string remote, string expected)
        {
            Assert.Equal(expected, RepoUrlResolver.Sanitize(remote));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData(@"C:\work\repo")]
        [InlineData("file:///c:/work/repo")]
        [InlineData("not a url")]
        public void Sanitize_ReturnsNullForUnusableRemotes(string remote)
        {
            Assert.Null(RepoUrlResolver.Sanitize(remote));
        }

        [Fact]
        public void Resolve_ReadsOriginFromParentGitConfig()
        {
            string root = Path.Combine(Path.GetTempPath(), "cx-repourl-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(Path.Combine(root, ".git"));
                Directory.CreateDirectory(Path.Combine(root, "src", "app"));
                File.WriteAllText(Path.Combine(root, ".git", "config"),
                    "[core]\n\trepositoryformatversion = 0\n[remote \"origin\"]\n\turl = https://user:pw@github.com/acme/repo.git\n\tfetch = +refs/heads/*:refs/remotes/origin/*\n");

                Assert.Equal("https://github.com/acme/repo", RepoUrlResolver.Resolve(Path.Combine(root, "src", "app")));
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        [Fact]
        public void Resolve_ReturnsNullWhenNoGitConfigOrNoOrigin()
        {
            string root = Path.Combine(Path.GetTempPath(), "cx-repourl-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(Path.Combine(root, ".git"));
                File.WriteAllText(Path.Combine(root, ".git", "config"), "[core]\n\tbare = false\n");

                Assert.Null(RepoUrlResolver.Resolve(root));
                Assert.Null(RepoUrlResolver.Resolve(null));
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        [Fact]
        public void Resolve_DoesNotCacheMissingOrigin_SoALaterRemoteIsPickedUp()
        {
            string root = Path.Combine(Path.GetTempPath(), "cx-repourl-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(Path.Combine(root, ".git"));
                string gitConfig = Path.Combine(root, ".git", "config");
                File.WriteAllText(gitConfig, "[core]\n\tbare = false\n");
                Assert.Null(RepoUrlResolver.Resolve(root));

                File.WriteAllText(gitConfig, "[remote \"origin\"]\n\turl = git@github.com:acme/later.git\n");

                Assert.Equal("https://github.com/acme/later", RepoUrlResolver.Resolve(root));
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        [Fact]
        public void Resolve_MoreFoldersThanCacheLimit_StillResolvesEveryFolder()
        {
            string root = Path.Combine(Path.GetTempPath(), "cx-repourl-" + Guid.NewGuid().ToString("N"));
            try
            {
                for (int i = 0; i < 120; i++)
                {
                    string folder = Path.Combine(root, "repo" + i);
                    Directory.CreateDirectory(Path.Combine(folder, ".git"));
                    File.WriteAllText(Path.Combine(folder, ".git", "config"),
                        "[remote \"origin\"]\n\turl = https://github.com/acme/repo" + i + ".git\n");

                    Assert.Equal("https://github.com/acme/repo" + i, RepoUrlResolver.Resolve(folder));
                }

                Assert.Equal("https://github.com/acme/repo0", RepoUrlResolver.Resolve(Path.Combine(root, "repo0")));
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }
    }
}
