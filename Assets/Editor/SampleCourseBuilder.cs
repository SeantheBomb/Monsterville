using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

//Monsterville menu: lays out a sample platforming course in the open scene using the thejump / smalljump prefabs.
//Everything it makes lives under one "Sample Course (generated)" object, so running it again rebuilds it from scratch
//and "Remove" deletes it. Undo (Ctrl+Z) works for both.
//
//All heights are measured up from the top of the ground and all x values from just ahead of Steven, in world units.
//The numbers come from KittykatMove: Steven jumps 1.15 high (1.0 ledge + 0.15 clearance) and 3.1 wide at full speed.
public static class SampleCourseBuilder
{
    const string RootName = "Sample Course (generated)";
    const string BlockPrefabPath = "Assets/Prefabs/CarryBlock.prefab";
    const string BigPlatformPath = "Assets/Prefabs/thejump.prefab";
    const string SmallPlatformPath = "Assets/Prefabs/smalljump.prefab";
    //the art the Freezer already uses for the pickup (a 1x1 unit sprite)
    const string BlockSpriteGuid = "d634225e760b05748bbedea51ed658e1";

    [MenuItem("Monsterville/Build Sample Platforming Course")]
    static void Build()
    {
        PlatformerMotor motor = Object.FindFirstObjectByType<PlatformerMotor>();
        KittykatMove oldMotor = motor == null ? Object.FindFirstObjectByType<KittykatMove>() : null;
        Component steven = motor != null ? motor : oldMotor;
        if (steven == null)
        {
            EditorUtility.DisplayDialog("Sample course", "No PlatformerMotor (Steven) in the open scene.", "OK");
            return;
        }
        if (!FindGround(out float groundTop, out float groundRight))
        {
            EditorUtility.DisplayDialog("Sample course", "Couldn't find a ground BoxCollider2D in the open scene.", "OK");
            return;
        }

        GameObject bigPlatform = AssetDatabase.LoadAssetAtPath<GameObject>(BigPlatformPath);
        GameObject smallPlatform = AssetDatabase.LoadAssetAtPath<GameObject>(SmallPlatformPath);
        GameObject block = GetOrCreateBlockPrefab(motor != null ? motor.GravityScale : oldMotor.GravityScale);
        if (bigPlatform == null || smallPlatform == null || block == null)
        {
            EditorUtility.DisplayDialog("Sample course", "Missing prefab: thejump, smalljump or the carry block.", "OK");
            return;
        }

        Remove(false);
        Undo.IncrementCurrentGroup();

        float originX = steven.transform.position.x + 2f;
        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Build sample course");

        //x = left edge, top = height of the standing surface above the ground. Every platform is 2 wide.
        Transform s1 = Section(root, "1 Warm-up: gaps of 1, 1.5 and 2 (jump width is 3)");
        Platform(s1, bigPlatform, originX, groundTop, 0f, 1f);
        Platform(s1, bigPlatform, originX, groundTop, 3f, 1f);
        Platform(s1, bigPlatform, originX, groundTop, 6.5f, 1f);
        Platform(s1, bigPlatform, originX, groundTop, 10.5f, 1f);

        Transform s2 = Section(root, "2 Stairs: every step is the full 1 unit jump");
        Platform(s2, bigPlatform, originX, groundTop, 13.5f, 2f);
        Platform(s2, bigPlatform, originX, groundTop, 16.5f, 3f);
        Platform(s2, bigPlatform, originX, groundTop, 19.5f, 2f);
        Platform(s2, bigPlatform, originX, groundTop, 22.5f, 1f);

        //6 wide gap = twice the jump width. The block (1 high) fills the 1 deep pit so its top is level with both platforms
        Transform s3 = Section(root, "3 Block bridge: 6 unit gap, throw the block into the middle");
        Block(s3, block, originX, groundTop, 24.0f, 1f);
        Platform(s3, bigPlatform, originX, groundTop, 30.5f, 1f);

        //the next platform is 2 units above this one, too high to jump. Pick the block up out of the pit, set it down
        //at the end of the platform (tap), hop on it and then jump across
        Transform s4 = Section(root, "4 Too tall: +2 ledge, use the block as a step");
        Block(s4, block, originX, groundTop, 33.2f, 0f);
        Platform(s4, bigPlatform, originX, groundTop, 34.0f, 3f);

        //6 wide gap again, with smalljump moving back and forth across the middle
        Transform s5 = Section(root, "5 Moving platform");
        Platform(s5, smallPlatform, originX, groundTop, 38.0f, 3f);
        Platform(s5, bigPlatform, originX, groundTop, 42.0f, 3f);

        CarryRigidbody carrier = steven.GetComponent<CarryRigidbody>();
        if (carrier != null)
            TuneThrow(carrier);

        float courseRight = originX + 44f;
        if (courseRight > groundRight)
            Debug.LogWarning("Sample course runs past the end of the ground (" + courseRight + " > " + groundRight + ")");

        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        Debug.Log("Sample course built from x=" + originX + " to x=" + courseRight + ", ground top y=" + groundTop + ". Ctrl+Z undoes it.");
    }

    [MenuItem("Monsterville/Remove Sample Platforming Course")]
    static void RemoveMenu()
    {
        Remove(true);
    }

    static void Remove(bool log)
    {
        foreach (GameObject go in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (go.name != RootName)
                continue;
            Undo.DestroyObjectImmediate(go);
            if (log)
                Debug.Log("Sample course removed.");
        }
    }

    //the widest BoxCollider2D in the scene is the ground. Returns its top and right edge
    static bool FindGround(out float top, out float right)
    {
        top = right = 0f;
        float widest = 0f;
        foreach (BoxCollider2D box in Object.FindObjectsByType<BoxCollider2D>(FindObjectsSortMode.None))
        {
            if (box.isTrigger || box.usedByEffector)
                continue;
            Vector3 scale = box.transform.lossyScale;
            float width = box.size.x * Mathf.Abs(scale.x);
            if (width <= widest)
                continue;
            widest = width;
            Vector3 center = box.transform.TransformPoint(box.offset);
            top = center.y + box.size.y * Mathf.Abs(scale.y) * 0.5f;
            right = center.x + width * 0.5f;
        }
        return widest > 0f;
    }

    static Transform Section(GameObject root, string name)
    {
        GameObject section = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(section, "Build sample course");
        section.transform.SetParent(root.transform);
        return section.transform;
    }

    //placed by its collider, not its pivot: left edge at x, top surface at ground + top
    static GameObject Platform(Transform parent, GameObject prefab, float originX, float groundTop, float left, float top)
    {
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        Undo.RegisterCreatedObjectUndo(go, "Build sample course");

        BoxCollider2D box = go.GetComponent<BoxCollider2D>();
        Vector3 scale = go.transform.lossyScale;
        float leftOffset = (box.offset.x - box.size.x * 0.5f) * scale.x;
        float topOffset = (box.offset.y + box.size.y * 0.5f) * scale.y;
        go.transform.position = new Vector3(originX + left - leftOffset, groundTop + top - topOffset, 0f);
        go.name = prefab.name + " (x" + left + ", +" + top + ")";
        return go;
    }

    //a block standing on a surface 'top' above the ground, centred on x
    static GameObject Block(Transform parent, GameObject prefab, float originX, float groundTop, float centerX, float top)
    {
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        Undo.RegisterCreatedObjectUndo(go, "Build sample course");
        //the block's pivot is at its feet, so it just sits on the surface
        go.transform.position = new Vector3(originX + centerX, groundTop + top + 0.02f, 0f);
        return go;
    }

    //1x1 block with the Freezer's art, on the Pickup layer, using the same gravity as Steven so throws feel like his jumps
    static GameObject GetOrCreateBlockPrefab(float gravityScale)
    {
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(BlockPrefabPath);
        if (existing != null)
            return existing;

        GameObject go = new GameObject("Carry Block");
        int pickupLayer = LayerMask.NameToLayer("Pickup");
        if (pickupLayer >= 0)
            go.layer = pickupLayer;
        else
            Debug.LogWarning("No 'Pickup' layer found, the carry block was left on Default and Steven can't pick it up.");

        SpriteRenderer sprite = go.AddComponent<SpriteRenderer>();
        sprite.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GUIDToAssetPath(BlockSpriteGuid));

        BoxCollider2D box = go.AddComponent<BoxCollider2D>();
        box.size = Vector2.one;
        box.offset = new Vector2(0f, 0.5f);   //the sprite's pivot is at its feet, so the box sits above the pivot

        Rigidbody2D body = go.AddComponent<Rigidbody2D>();
        body.mass = 10f;
        body.gravityScale = gravityScale;
        body.constraints = RigidbodyConstraints2D.FreezeRotation;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        go.AddComponent<CarryRigidbodyPickup>();

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(go, BlockPrefabPath);
        Object.DestroyImmediate(go);
        return saved;
    }

    //the scene's saved values win over the script defaults, so push the tuned throw numbers into Steven's component
    static void TuneThrow(CarryRigidbody carrier)
    {
        SerializedObject so = new SerializedObject(carrier);
        so.FindProperty("tapPlaceTime").floatValue = 0.15f;
        so.FindProperty("minThrowRange").floatValue = 1f;
        so.FindProperty("maxThrowRange").floatValue = 7f;
        so.FindProperty("maxChargeTime").floatValue = 2f;
        so.FindProperty("throwAngle").floatValue = 45f;
        so.ApplyModifiedProperties();
    }
}
