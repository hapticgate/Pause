// This build's CFBundleVersion for AppBuild.cs (the forced-update check, docs/force-update.md). BuildIOSRelease
// writes it into the exported Info.plist (the Android version code, or PAUSE_IOS_BUILD_NUMBER). 0 when it is
// missing or not a whole number: the check then never asks for an update.

#import <Foundation/Foundation.h>

extern "C" int PauseBundleVersion(void)
{
    @autoreleasepool {
        id value = [[NSBundle mainBundle] objectForInfoDictionaryKey:@"CFBundleVersion"];
        if (![value isKindOfClass:[NSString class]]) return 0;
        NSScanner* scanner = [NSScanner scannerWithString:(NSString*)value];
        NSInteger n = 0;
        if (![scanner scanInteger:&n] || !scanner.isAtEnd || n <= 0 || n > 100000000) return 0;
        return (int)n;
    }
}
