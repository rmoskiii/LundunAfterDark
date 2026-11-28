#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;
using UnityEngine;

/// G8.1c: after every iOS build, checks the generated Xcode project for clip capture:
///   • ReplayKit.framework is linked to the UnityFramework target (added if missing; idempotent),
///   • LundunClips.mm is in the project and compiled in UnityFramework's sources.
/// Photos ("Save Video" in the share sheet) uses the NSPhotoLibraryAddUsageDescription that LundunIosBuild.cs (G8.1a)
/// already adds; nothing else in Info.plist changes. LundunIosBuild.cs and LundunAudioSessionBuild.cs are not touched.
public static class LundunClipsBuild
{
    const string Plugin = "LundunClips.mm";

    [PostProcessBuild(120)]
    public static void Check(BuildTarget target, string buildPath)
    {
        if (target != BuildTarget.iOS) return;
        string projPath = PBXProject.GetPBXProjectPath(buildPath);
        if (!File.Exists(projPath)) { Debug.LogError("[Clips] Xcode project not found at " + projPath + ": ReplayKit link not checked"); return; }
        PBXProject proj = new PBXProject();
        proj.ReadFromFile(projPath);
        string fw = proj.GetUnityFrameworkTargetGuid();

        if (proj.ContainsFramework(fw, "ReplayKit.framework")) Debug.Log("[Clips] Xcode: ReplayKit.framework is linked to UnityFramework");
        else
        {
            proj.AddFrameworkToProject(fw, "ReplayKit.framework", false);
            proj.WriteToFile(projPath);
            Debug.Log("[Clips] Xcode: ReplayKit.framework was missing from UnityFramework: added");
        }

        string text = File.ReadAllText(projPath);
        bool inProject = text.Contains(Plugin);
        bool inSources = text.Contains(Plugin + " in Sources");
        if (inProject && inSources) Debug.Log("[Clips] Xcode: " + Plugin + " is compiled in the project's sources");
        else Debug.LogError("[Clips] Xcode: " + Plugin + (inProject ? " is in the project but not in a Sources phase" : " is missing from the project") +
                            ": SAVE CLIP won't work. Check Assets/Plugins/iOS/" + Plugin + " is enabled for iOS.");
        Debug.Log("[Clips] Xcode: ReplayKit's clip API is deprecated in the iOS 27 SDK (Apple lists it for iOS 15 to 27); its warnings " +
                  "are silenced in " + Plugin + " only. If Xcode refuses it, that's to be reported, not worked around.");
    }
}
#endif
