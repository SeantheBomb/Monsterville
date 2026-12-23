using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

//Turns each character's .aseprite file into a CharacterAnimations asset next to it ("Steve.aseprite" -> "Steve.animations.asset").
//It runs by itself every time an .aseprite file under Assets/_Art/Characters is imported, so the workflow for art is:
//save in Aseprite, switch to Unity, done. The Aseprite importer already makes one animation clip per tag;
//this reads those clips, sorts them into Idle / Run / Jump / Hurt / Punch / Block by tag name, and warns about problems.
public class CharacterAnimationsBaker : AssetPostprocessor
{
    const string WatchFolder = "Assets/_Art/Characters";

    //new art dropped into the characters folder starts at 32 pixels per unit, so 32px of art = 1 unit.
    //Only runs the first time a file is imported (importSettingsMissing), so it never changes art that was already set up
    void OnPreprocessAsset()
    {
        if (!assetImporter.importSettingsMissing || !assetPath.StartsWith(WatchFolder))
            return;

        if (assetImporter is TextureImporter texture)
        {
            if (texture.textureType == TextureImporterType.Sprite)
                texture.spritePixelsPerUnit = 32f;
            return;
        }

        //the Aseprite importer keeps this setting in the same place the texture importer does
        SerializedObject importer = new SerializedObject(assetImporter);
        SerializedProperty pixelsPerUnit = importer.FindProperty("m_TextureImporterSettings.m_SpritePixelsToUnits");
        if (pixelsPerUnit != null)
        {
            pixelsPerUnit.floatValue = 32f;
            importer.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        foreach (string path in imported)
        {
            if (!path.EndsWith(".aseprite") || !path.StartsWith(WatchFolder))
                continue;
            string asepritePath = path;
            //wait until the import has finished before reading what it made
            EditorApplication.delayCall += () => Bake(asepritePath);
        }
    }

    [MenuItem("Assets/Monsterville/Bake Character Animations", true)]
    static bool CanBakeSelected()
    {
        return Selection.activeObject != null && AssetDatabase.GetAssetPath(Selection.activeObject).EndsWith(".aseprite");
    }

    [MenuItem("Assets/Monsterville/Bake Character Animations")]
    static void BakeSelected()
    {
        CharacterAnimations result = Bake(AssetDatabase.GetAssetPath(Selection.activeObject));
        if (result != null)
            Selection.activeObject = result;
    }

    static AnimState? Match(string tagName)
    {
        switch (tagName.Trim().ToLowerInvariant())
        {
            case "idle": return AnimState.Idle;
            case "run": return AnimState.Run;
            case "jump": return AnimState.Jump;
            case "hurt": return AnimState.Hurt;
            case "punch":
            case "attack": return AnimState.Punch;
            case "block": return AnimState.Block;
            default: return null;
        }
    }

    public static CharacterAnimations Bake(string asepritePath)
    {
        List<AnimationClip> clips = new List<AnimationClip>();
        List<Sprite> sprites = new List<Sprite>();
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(asepritePath))
        {
            if (asset is AnimationClip clip)
                clips.Add(clip);
            else if (asset is Sprite sprite)
                sprites.Add(sprite);
        }
        if (clips.Count == 0 && sprites.Count == 0)
        {
            Debug.LogWarning("[Characters] " + asepritePath + " has no sprites yet, nothing to bake.");
            return null;
        }

        string assetPath = Path.ChangeExtension(asepritePath, null) + ".animations.asset";
        CharacterAnimations set = AssetDatabase.LoadAssetAtPath<CharacterAnimations>(assetPath);
        bool isNew = set == null;
        if (isNew)
            set = ScriptableObject.CreateInstance<CharacterAnimations>();

        set.idle = set.run = set.jump = set.hurt = set.punch = set.block = null;
        List<string> unmatched = new List<string>();
        foreach (AnimationClip clip in clips)
        {
            AnimState? state = Match(clip.name);
            if (state == null)
            {
                unmatched.Add(clip.name);
                continue;
            }
            FrameAnimation animation = FromClip(clip);
            if (animation == null)
                continue;
            switch (state.Value)
            {
                case AnimState.Idle: set.idle = animation; break;
                case AnimState.Run: set.run = animation; break;
                case AnimState.Jump: set.jump = animation; break;
                case AnimState.Hurt: set.hurt = animation; break;
                case AnimState.Punch: set.punch = animation; break;
                case AnimState.Block: set.block = animation; break;
            }
        }

        //no tags at all (work in progress): one animation is the idle, no animation is a still picture
        if (set.idle == null && clips.Count == 1 && unmatched.Count == 1)
        {
            set.idle = FromClip(clips[0]);
            Debug.Log("[Characters] " + asepritePath + " has no tags yet, using its animation as Idle.");
            unmatched.Clear();
        }
        if (set.idle == null && sprites.Count > 0)
            set.idle = new FrameAnimation { frames = new[] { sprites.OrderBy(s => s.name).First() }, durations = new[] { 1f } };

        if (unmatched.Count > 0)
            Debug.LogWarning("[Characters] " + asepritePath + ": ignoring tags the game doesn't use: " + string.Join(", ", unmatched)
                + ". The ones it uses are Idle, Run, Jump, Hurt, Punch (or Attack) and Block.");

        if (isNew)
            AssetDatabase.CreateAsset(set, assetPath);
        CropToCanvas(asepritePath, assetPath, set);
        EditorUtility.SetDirty(set);
        AssetDatabase.SaveAssets();

        HookUpPoof(asepritePath, set);

        Debug.Log("[Characters] Baked " + assetPath + ": " + string.Join(", ", new[] {
            Describe("Idle", set.idle), Describe("Run", set.run), Describe("Jump", set.jump),
            Describe("Hurt", set.hurt), Describe("Punch", set.punch), Describe("Block", set.block) }));
        return set;
    }

    //Odette's death poof: a file called "Poof.aseprite" in the characters folder is picked up as the animation of the
    //DeathPoof prefab (Assets/Prefabs/DeathPoof.prefab), which centipedes spawn when they vanish
    static void HookUpPoof(string asepritePath, CharacterAnimations set)
    {
        if (!Path.GetFileNameWithoutExtension(asepritePath).Equals("poof", System.StringComparison.OrdinalIgnoreCase))
            return;
        const string prefabPath = "Assets/Prefabs/DeathPoof.prefab";
        GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null ? PrefabUtility.LoadPrefabContents(prefabPath) : null;
        if (root == null)
            return;
        CharacterAnimator animator = root.GetComponentInChildren<CharacterAnimator>();
        if (animator != null)
        {
            animator.animations = set;
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Debug.Log("[Characters] DeathPoof prefab now plays " + asepritePath);
        }
        PrefabUtility.UnloadPrefabContents(root);
    }

    static string Describe(string name, FrameAnimation animation)
    {
        return name + (animation != null && animation.IsValid ? " " + animation.frames.Length + "f" : " (missing, uses Idle)");
    }

    //the importer gives each tag a clip that swaps the sprite on a SpriteRenderer. Read those swaps back out as frames
    static FrameAnimation FromClip(AnimationClip clip)
    {
        EditorCurveBinding? binding = AnimationUtility.GetObjectReferenceCurveBindings(clip)
            .Where(b => b.type == typeof(SpriteRenderer) && b.propertyName == "m_Sprite")
            .Select(b => (EditorCurveBinding?)b).FirstOrDefault();
        if (binding == null)
            return null;

        ObjectReferenceKeyframe[] keys = AnimationUtility.GetObjectReferenceCurve(clip, binding.Value);
        List<Sprite> frames = new List<Sprite>();
        List<float> durations = new List<float>();
        for (int i = 0; i < keys.Length; i++)
        {
            Sprite sprite = keys[i].value as Sprite;
            float end = i + 1 < keys.Length ? keys[i + 1].time : clip.length;
            float duration = Mathf.Max(end - keys[i].time, 0f);

            //the importer ends each clip with a repeat of the last frame, fold repeats into the frame before
            if (frames.Count > 0 && frames[frames.Count - 1] == sprite)
                durations[durations.Count - 1] += duration;
            else
            {
                frames.Add(sprite);
                durations.Add(duration);
            }
        }
        for (int i = 0; i < durations.Count; i++)
            durations[i] = Mathf.Max(durations[i], 0.01f);
        return new FrameAnimation { frames = frames.ToArray(), durations = durations.ToArray() };
    }

    //Pixels drawn outside the Aseprite canvas still get imported, which makes that frame a bigger sprite and shifts the character.
    //Frames like that are replaced with copies cropped to the canvas (saved inside the .animations.asset), so stray art never shows in game.
    static void CropToCanvas(string asepritePath, string assetPath, CharacterAnimations set)
    {
        //throw away copies from the last bake
        foreach (Object old in AssetDatabase.LoadAllAssetsAtPath(assetPath))
            if (old is Sprite)
                Object.DestroyImmediate(old, true);

        byte[] header = new byte[12];
        using (FileStream file = File.OpenRead(asepritePath))
            if (file.Read(header, 0, 12) < 12)
                return;
        int canvasWidth = header[8] | (header[9] << 8);
        int canvasHeight = header[10] | (header[11] << 8);

        //where the pivot sits on the canvas, from the importer's default pivot setting (this is how the importer places it)
        int alignment = new SerializedObject(AssetImporter.GetAtPath(asepritePath)).FindProperty("m_AsepriteImporterSettings.m_DefaultPivotAlignment").intValue;
        float[] fx = { .5f, 0f, .5f, 1f, 0f, 1f, 0f, .5f, 1f };
        float[] fy = { .5f, 1f, 1f, 1f, .5f, .5f, 0f, 0f, 0f };
        if (alignment < 0 || alignment >= fx.Length)
        {
            Debug.LogWarning("[Characters] " + asepritePath + " uses a custom pivot, so frames can't be cropped to the canvas.");
            return;
        }

        Dictionary<Sprite, Sprite> cropped = new Dictionary<Sprite, Sprite>();
        foreach (FrameAnimation animation in new[] { set.idle, set.run, set.jump, set.hurt, set.punch, set.block })
        {
            if (animation == null || animation.frames == null)
                continue;
            for (int i = 0; i < animation.frames.Length; i++)
            {
                Sprite sprite = animation.frames[i];
                if (sprite == null)
                    continue;
                if (!cropped.TryGetValue(sprite, out Sprite replacement))
                {
                    replacement = Crop(sprite, canvasWidth, canvasHeight, fx[alignment], fy[alignment], assetPath, set);
                    cropped[sprite] = replacement;
                }
                animation.frames[i] = replacement;
            }
        }
    }

    static Sprite Crop(Sprite sprite, int canvasWidth, int canvasHeight, float pivotFractionX, float pivotFractionY, string assetPath, CharacterAnimations set)
    {
        Rect rect = sprite.rect;
        //the canvas' corner in the texture, found from the pivot
        float canvasX = rect.x + sprite.pivot.x - pivotFractionX * canvasWidth;
        float canvasY = rect.y + sprite.pivot.y - pivotFractionY * canvasHeight;
        float left = Mathf.Max(rect.xMin, canvasX), right = Mathf.Min(rect.xMax, canvasX + canvasWidth);
        float bottom = Mathf.Max(rect.yMin, canvasY), top = Mathf.Min(rect.yMax, canvasY + canvasHeight);
        if (right <= left || top <= bottom || (left <= rect.xMin && right >= rect.xMax && bottom <= rect.yMin && top >= rect.yMax))
            return sprite;

        Rect crop = new Rect(left, bottom, right - left, top - bottom);
        Vector2 pivot = new Vector2((rect.x + sprite.pivot.x - crop.x) / crop.width, (rect.y + sprite.pivot.y - crop.y) / crop.height);
        Sprite result = Sprite.Create(sprite.texture, crop, pivot, sprite.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        result.name = sprite.name + " (cropped)";
        AssetDatabase.AddObjectToAsset(result, set);
        Debug.Log("[Characters] " + assetPath + ": '" + sprite.name + "' had artwork outside the " + canvasWidth + "x" + canvasHeight
            + " canvas, cropped it to the canvas.");
        return result;
    }
}
