using System.Runtime.Versioning;
using Sidekick.Common.Platform.Linux.Crashes;
using Xunit;

namespace Sidekick.Common.Platform.Tests;

[SupportedOSPlatform(PlatformNames.Linux)]
public class CrashDetailsTests
{
    [Fact]
    public void KeepsWhatCrashedAndTheFirstTwoThreads()
    {
        var text = CrashDetails.Shorten("""
                                                   PID: 42 (WebKitWebProces)
                                        Signal: 11 (SEGV)
                                  Command Line: /usr/bin/something --with a secret
                                       Message: Process 42 dumped core.

                                                Module libc.so.6 from deb glibc
                                                Stack trace of thread 42:
                                                #0  0x01 crashed (libexample.so + 0x1)
                                                Stack trace of thread 43:
                                                #0  0x02 poll (libc.so.6 + 0x2)
                                                Stack trace of thread 44:
                                                #0  0x03 wait (libc.so.6 + 0x3)
                                  """);

        Assert.Contains("Signal: 11 (SEGV)", text);
        Assert.Contains("crashed (libexample.so + 0x1)", text);
        Assert.Contains("thread 43", text);
        Assert.DoesNotContain("thread 44", text);
        Assert.DoesNotContain("Module", text);
        Assert.DoesNotContain("secret", text);
    }
}
