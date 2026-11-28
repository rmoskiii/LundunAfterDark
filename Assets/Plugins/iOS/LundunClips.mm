// G8.1c: clip capture (iPhone). ReplayKit's rolling clip buffer (RPScreenRecorder, iOS 15+): while CLIPS is on, iOS keeps
// the last 15 seconds of the game (picture and the game's own sound; the microphone is never used) and exports them
// to a video file on request. The share sheet then offers the file (Save Video, TikTok, Instagram, Messages…).
// Called from LundunClips.cs (iPhone builds only). It tells the game through
// UnitySendMessage("LundunClips", "OnNative", "sequence|event|a|b"), always on the main thread. Events:
//   started                     buffering is running
//   startfailed|code            iOS refused (code -5801: the player didn't allow screen recording) or it's unavailable
//   stopped|code                iOS stopped the recording itself (another recording, an interruption)
//   stoppedbyplayer             after LundunClips_Stop
//   exported|path               the clip file is ready
//   exportfailed|code|path      the export didn't work
//   sheetclosed|shared/cancelled/failed
//
// ReplayKit's clip API is listed by Apple as available iOS 15.0 to 27.0 (deprecated in the iOS 27 SDK; ScreenCaptureKit
// is the newer API). Agreed for G8.1c: ReplayKit only. The deprecation warnings are silenced in this file only.
// It never changes the audio session (category, mode or options): that stays with Unity and LundunAudioSession.mm.
#import <UIKit/UIKit.h>
#import <ReplayKit/ReplayKit.h>

extern UIViewController* UnityGetGLViewController();
extern "C" void UnitySendMessage(const char* obj, const char* method, const char* msg);

#pragma clang diagnostic push
#pragma clang diagnostic ignored "-Wdeprecated-declarations"

static int lcSequence = 0;

static void LCSend(NSString* event, NSString* a, NSString* b)
{
    NSString* e = event, *x = a ?: @"", *y = b ?: @"";
    dispatch_async(dispatch_get_main_queue(), ^{
        lcSequence++;
        NSString* msg = [NSString stringWithFormat:@"%d|%@|%@|%@", lcSequence, e, x, y];
        UnitySendMessage("LundunClips", "OnNative", [msg UTF8String]);
    });
}

static void LCLog(NSString* s) { NSLog(@"[Clips] native: %@", s); }

@interface LundunClipsDelegate : NSObject <RPScreenRecorderDelegate>
@end

@implementation LundunClipsDelegate
- (void)screenRecorder:(RPScreenRecorder*)screenRecorder didStopRecordingWithPreviewViewController:(RPPreviewViewController*)previewViewController error:(NSError*)error
{
    LCLog([NSString stringWithFormat:@"stopped by iOS (%ld)", (long)error.code]);
    LCSend(@"stopped", [NSString stringWithFormat:@"%ld", (long)error.code], nil);
}
- (void)screenRecorderDidChangeAvailability:(RPScreenRecorder*)screenRecorder
{
    LCLog([NSString stringWithFormat:@"availability: %d", screenRecorder.available ? 1 : 0]);
    LCSend(@"availability", screenRecorder.available ? @"1" : @"0", nil);
}
@end

static LundunClipsDelegate* lcDelegate = nil;

static RPScreenRecorder* LCRecorder()
{
    RPScreenRecorder* r = [RPScreenRecorder sharedRecorder];
    if (lcDelegate == nil) { lcDelegate = [[LundunClipsDelegate alloc] init]; }
    if (r.delegate != lcDelegate) r.delegate = lcDelegate;
    return r;
}

extern "C" int LundunClips_IsAvailable() { return LCRecorder().available ? 1 : 0; }
extern "C" int LundunClips_IsBuffering() { return LCRecorder().recording ? 1 : 0; }

/// Starts the rolling buffer (iOS asks the player the first time, and may ask again later).
extern "C" void LundunClips_Start()
{
    RPScreenRecorder* r = LCRecorder();
    if (r.recording) { LCLog(@"already buffering"); LCSend(@"started", nil, nil); return; }
    if (!r.available) { LCLog(@"not available"); LCSend(@"startfailed", @"unavailable", nil); return; }
    r.microphoneEnabled = NO;                                       // the game's sound only, never the microphone
    [r startClipBufferingWithCompletionHandler:^(NSError* error) {
        if (error != nil)
        {
            LCLog([NSString stringWithFormat:@"start failed: %ld %@", (long)error.code, error.localizedDescription]);
            LCSend(@"startfailed", [NSString stringWithFormat:@"%ld", (long)error.code], nil);
        }
        else { LCLog(@"buffering"); LCSend(@"started", nil, nil); }
    }];
}

extern "C" void LundunClips_Stop()
{
    RPScreenRecorder* r = LCRecorder();
    if (!r.recording) { LCSend(@"stoppedbyplayer", nil, nil); return; }
    [r stopClipBufferingWithCompletionHandler:^(NSError* error) {
        LCLog(error != nil ? [NSString stringWithFormat:@"stop: %ld", (long)error.code] : @"stopped (player)");
        LCSend(@"stoppedbyplayer", nil, nil);
    }];
}

/// Writes the most recent `seconds` (iOS caps it at 15 and at what's buffered) to `path` (overwritten if it exists).
extern "C" void LundunClips_Export(const char* path, double seconds)
{
    if (path == NULL) { LCSend(@"exportfailed", @"nopath", nil); return; }
    NSString* p = [NSString stringWithUTF8String:path];
    NSURL* url = [NSURL fileURLWithPath:p];
    [[NSFileManager defaultManager] removeItemAtURL:url error:nil];
    RPScreenRecorder* r = LCRecorder();
    if (!r.recording) { LCSend(@"exportfailed", @"notbuffering", p); return; }
    [r exportClipToURL:url duration:seconds completionHandler:^(NSError* error) {
        if (error != nil)
        {
            LCLog([NSString stringWithFormat:@"export failed: %ld %@", (long)error.code, error.localizedDescription]);
            LCSend(@"exportfailed", [NSString stringWithFormat:@"%ld", (long)error.code], p);
        }
        else { LCLog(@"exported"); LCSend(@"exported", p, nil); }
    }];
}

/// The share sheet with the video and one line of text. iPad: a popover anchored to the button (0..1, top left).
extern "C" void LundunClips_Share(const char* path, const char* text, float x, float y, float w, float h)
{
    if (path == NULL) { LCSend(@"sheetclosed", @"failed", nil); return; }
    NSURL* url = [NSURL fileURLWithPath:[NSString stringWithUTF8String:path]];
    if (![[NSFileManager defaultManager] fileExistsAtPath:url.path]) { LCSend(@"sheetclosed", @"failed", nil); return; }
    NSMutableArray* items = [NSMutableArray arrayWithObject:url];
    if (text != NULL) { NSString* t = [NSString stringWithUTF8String:text]; if (t.length > 0) [items addObject:t]; }
    UIActivityViewController* sheet = [[UIActivityViewController alloc] initWithActivityItems:items applicationActivities:nil];
    sheet.completionWithItemsHandler = ^(UIActivityType activityType, BOOL completed, NSArray* returnedItems, NSError* error) {
        LCSend(@"sheetclosed", completed ? @"shared" : @"cancelled", nil);
    };
    UIViewController* root = UnityGetGLViewController();
    if (root == nil) { LCSend(@"sheetclosed", @"failed", nil); return; }
    while (root.presentedViewController != nil) root = root.presentedViewController;
    UIPopoverPresentationController* pop = sheet.popoverPresentationController;
    if (pop != nil)
    {
        CGRect b = root.view.bounds;
        pop.sourceView = root.view;
        pop.sourceRect = CGRectMake(x * b.size.width, y * b.size.height, MAX(1.0, w * b.size.width), MAX(1.0, h * b.size.height));
        pop.permittedArrowDirections = UIPopoverArrowDirectionAny;
    }
    [root presentViewController:sheet animated:YES completion:nil];
}

#pragma clang diagnostic pop
