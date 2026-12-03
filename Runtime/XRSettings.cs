using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Management;
using static Google.XR.Cardboard.XRSettings;
using static UnityEngine.GraphicsBuffer;

namespace Google.XR.Cardboard
{
    [XRConfigurationData("Cardboard XR", "Google.XR.Cardboard.XRSettings")]
    [System.Serializable]
    public class XRSettings : ScriptableObject
    {
        /// <summary>
        /// Shown above the settings in the Unity editor.
        /// </summary>
        public const string HelpText =
            "Each eye is rendered smaller than the screen shows it, then enlarged and sharpened " +
            "as it is corrected for the lenses. These settings are fixed when the app is built. " +
            "Hover over a setting's name for what it does.\n\n" +
            "Single Pass rendering needs the OpenGL ES 3 graphics API (not Vulkan). Universal " +
            "Render Pipeline shaders, Shader Graph ones included, work with it as they are. " +
            "Built-in Render Pipeline shaders work too, but a Shader Graph shader for it must " +
            "be written to support multiview.\n\n" +
            "Resolution can be set as a width in pixels for each eye, which gives the same " +
            "picture and much the same GPU cost on every headset, or as a share of the " +
            "screen, which gives a headset with a smaller screen a smaller picture. About " +
            "1056 pixels wide, or the Balanced (58%) share of a 3664 x 1920 screen, is as much " +
            "as an Adreno 615 draws comfortably.";

        public enum RenderingPreset
        {
            SinglePass = 1,
            MultiPass = 0
        }

        [Tooltip("Single Pass draws both eyes together and is the faster of the two. It needs " +
            "OpenGL ES 3, not Vulkan. Multi Pass draws one eye and then the other.")]
        public RenderingPreset renderingMode = RenderingPreset.SinglePass;
        [HideInInspector]
        public bool isSPI = false;

        public enum ResolutionPreset
        {
            Full = 100,
            Quality = 66,
            Balanced = 58,
            Performance = 50,
            UltraPerformance = 33,
            Manual = 0
        }

        public enum ResolutionMode
        {
            TargetEyeWidth = 0,
            ShareOfScreen = 1
        }

        [Tooltip("How the size each eye is rendered at is given. Target Eye Width is a width in " +
            "pixels, the same on every headset. Share Of Screen is a percentage of the " +
            "headset's own screen, so a smaller screen gets a smaller picture.")]
        public ResolutionMode resolutionMode = ResolutionMode.TargetEyeWidth;

        [Range(256, 2048)]
        [Tooltip("The width in pixels each eye is rendered at. The height follows the shape of " +
            "the headset's screen, and a screen narrower than this is rendered at its own " +
            "size. The size is rounded to the nearest multiple of 16 pixels. Used when " +
            "Resolution Mode is Target Eye Width.")]
        public int targetEyeWidth = 1056;

        [Tooltip("How large each eye is rendered, as a share of the screen's size on each axis: " +
            "Full 100%, Quality 66%, Balanced 58% (recommended), Performance 50%, Ultra " +
            "Performance 33%, or Manual to give a figure. Choosing a preset also sets " +
            "Sharpening Value to that preset's own figure. The size is rounded to the nearest " +
            "multiple of 16 pixels.")]
        public ResolutionPreset resolutionPreset = ResolutionPreset.Balanced;
        [HideInInspector]
        public float resolutionScale = 58;

        [Range(10, 100)]
        [Tooltip("The size each eye is rendered at, as a percentage of the screen's size on " +
            "each axis. The size is rounded to the nearest multiple of 16 pixels.")]
        [HideInInspector]
        public float customResolutionScale = 58;


        [HideInInspector]
        public ResolutionPreset lastAppliedPreset = ResolutionPreset.Manual;

        [Range(0.0f, 1.0f)]
        [Tooltip("How strongly the picture is sharpened as it is enlarged for the screen. 0 " +
            "turns sharpening off, which costs no GPU time; any strength above 0 costs about " +
            "the same as any other. 0.25 is the default. Choosing a resolution preset sets " +
            "this to that preset's own figure, so set it afterwards.")]
        public float sharpeningValue = 0.25f;

        [Tooltip("Keeps head movement smooth at the display's refresh rate when the app renders " +
            "more slowly, by redrawing the last frame for the head's newest position on every " +
            "refresh. OpenGL ES 3 on Android only. Uses three sets of eye textures instead of " +
            "one. A device can override this with its CLASSVR_CARDBOARD_REPROJECTION system " +
            "setting (1 on, 0 off).")]
        public bool reprojection = true;

        [Tooltip("Tilting the head towards a shoulder turns the viewer, for someone who cannot " +
            "turn round where they sit. The plug-in adds the turn to the head pose, so no rig or " +
            "script is needed, and with reprojection it stays smooth however slowly the app " +
            "renders. Android only. Switch it off if the app turns the viewer from the head's " +
            "tilt itself, or they will turn twice. It can also be switched at run time with " +
            "Google.XR.Cardboard.TiltToSpin.")]
        public bool tiltToSpin = true;

        private void OnValidate()
        {
            isSPI = (renderingMode == RenderingPreset.SinglePass);

            customResolutionScale = Mathf.Round(customResolutionScale);

            resolutionScale = resolutionPreset == ResolutionPreset.Manual
                ? customResolutionScale
                : (float)resolutionPreset;

            if (resolutionPreset != lastAppliedPreset)
            {
                switch (resolutionPreset)
                {
                    case ResolutionPreset.Full: sharpeningValue = 0.00f; break;
                    case ResolutionPreset.Quality: sharpeningValue = 0.20f; break;
                    case ResolutionPreset.Balanced: sharpeningValue = 0.25f; break;
                    case ResolutionPreset.Performance: sharpeningValue = 0.30f; break;
                    case ResolutionPreset.UltraPerformance: sharpeningValue = 0.35f; break;
                    case ResolutionPreset.Manual:break;
                }

                lastAppliedPreset = resolutionPreset;
            }
        }
    }
}
#if UNITY_EDITOR
[CustomEditor(typeof(Google.XR.Cardboard.XRSettings))]
public class XRSettingsEditor : Editor
{
    public override void OnInspectorGUI()
    {
        var settings = (Google.XR.Cardboard.XRSettings)target;
        var so = new SerializedObject(settings);
        so.Update();

        EditorGUILayout.HelpBox(Google.XR.Cardboard.XRSettings.HelpText, MessageType.None);
        EditorGUILayout.Space();
        EditorGUILayout.PropertyField(so.FindProperty("renderingMode"));
        EditorGUILayout.PropertyField(so.FindProperty("resolutionMode"));

        if (settings.resolutionMode == Google.XR.Cardboard.XRSettings.ResolutionMode.TargetEyeWidth)
        {
            EditorGUILayout.PropertyField(so.FindProperty("targetEyeWidth"));
        }
        else
        {
            EditorGUILayout.PropertyField(so.FindProperty("resolutionPreset"));

            if (settings.resolutionPreset == Google.XR.Cardboard.XRSettings.ResolutionPreset.Manual)
            {
                EditorGUILayout.PropertyField(so.FindProperty("customResolutionScale"));
            }
        }

        EditorGUILayout.PropertyField(so.FindProperty("sharpeningValue"));
        EditorGUILayout.PropertyField(so.FindProperty("reprojection"));
        EditorGUILayout.PropertyField(so.FindProperty("tiltToSpin"));

        so.ApplyModifiedProperties();
    }
}
#endif
