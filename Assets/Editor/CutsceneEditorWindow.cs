using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

//Window > Cutscene Editor. Edit a cutscene's stage, actors and steps without touching code: add, reorder and delete steps,
//write dialogue, build Steven's dialogue choices (each can jump to a label and set a flag), drag actors and walk-to
//spots around in the Scene view, check for mistakes, and preview in Play Mode.
public class CutsceneEditorWindow : EditorWindow
{

    CutsceneAsset asset;
    Vector2 scroll;
    int selected = -1;
    bool showStage = true, showActors = true, showHandles = true;
    readonly List<string> problems = new List<string>();
    static readonly Color[] kindColors = {
        new Color(1f, 0.85f, 0.28f), new Color(0.55f, 0.92f, 0.70f), new Color(0.50f, 0.82f, 0.92f), new Color(0.50f, 0.82f, 0.92f),
        new Color(0.75f, 0.75f, 0.75f), new Color(0.55f, 0.92f, 0.70f), new Color(0.97f, 0.52f, 0.68f), new Color(0.8f, 0.6f, 1f),
        new Color(0.3f, 0.3f, 0.3f), new Color(1f, 0.6f, 0.4f), new Color(1f, 0.85f, 0.28f), new Color(0.97f, 0.52f, 0.68f),
        new Color(0.9f, 0.9f, 0.5f), new Color(0.9f, 0.9f, 0.5f), new Color(0.6f, 0.6f, 0.9f), new Color(0.9f, 0.4f, 0.4f) };

    [MenuItem("Window/Cutscene Editor")]
    static void Open()
    {
        GetWindow<CutsceneEditorWindow>("Cutscene Editor").minSize = new Vector2(460f, 400f);
    }

    //double-clicking a cutscene asset opens it here
    [UnityEditor.Callbacks.OnOpenAsset]
    static bool OnOpen(int instanceId, int line)
    {
        CutsceneAsset opened = EditorUtility.InstanceIDToObject(instanceId) as CutsceneAsset;
        if (opened == null)
            return false;
        CutsceneEditorWindow window = GetWindow<CutsceneEditorWindow>("Cutscene Editor");
        window.asset = opened;
        window.selected = -1;
        return true;
    }

    private void OnEnable() { SceneView.duringSceneGui += OnScene; }
    private void OnDisable() { SceneView.duringSceneGui -= OnScene; }
    private void OnSelectionChange()
    {
        CutsceneAsset picked = Selection.activeObject as CutsceneAsset;
        if (picked != null && picked != asset)
        {
            asset = picked;
            selected = -1;
            Repaint();
        }
    }

    //---------------------------------------------------------------------------------------------------------------

    private void OnGUI()
    {
        DrawToolbar();
        if (asset == null)
        {
            EditorGUILayout.HelpBox("Pick a cutscene above, or make a new one. Double-clicking a cutscene asset in the Project window also opens it here.", MessageType.Info);
            return;
        }

        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUI.BeginChangeCheck();
        Undo.RecordObject(asset, "Edit Cutscene");

        showStage = EditorGUILayout.BeginFoldoutHeaderGroup(showStage, "Stage");
        if (showStage)
            DrawStage();
        EditorGUILayout.EndFoldoutHeaderGroup();

        showActors = EditorGUILayout.BeginFoldoutHeaderGroup(showActors, "Actors (" + asset.actors.Count + ")");
        if (showActors)
            DrawActors();
        EditorGUILayout.EndFoldoutHeaderGroup();

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("Steps (" + asset.steps.Count + ")", EditorStyles.boldLabel);
        DrawSteps();
        DrawAddBar();

        if (problems.Count > 0)
        {
            EditorGUILayout.Space(6);
            foreach (string p in problems)
                EditorGUILayout.HelpBox(p, MessageType.Warning);
        }

        if (EditorGUI.EndChangeCheck())
        {
            EditorUtility.SetDirty(asset);
            SceneView.RepaintAll();
        }
        EditorGUILayout.EndScrollView();
    }

    void DrawToolbar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        EditorGUI.BeginChangeCheck();
        CutsceneAsset picked = (CutsceneAsset)EditorGUILayout.ObjectField(asset, typeof(CutsceneAsset), false, GUILayout.MinWidth(160f));
        if (EditorGUI.EndChangeCheck())
        {
            asset = picked;
            selected = -1;
            problems.Clear();
        }
        if (GUILayout.Button("New", EditorStyles.toolbarButton, GUILayout.Width(44f)))
            CreateNew();
        GUI.enabled = asset != null;
        if (GUILayout.Button("Check", EditorStyles.toolbarButton, GUILayout.Width(52f)))
            Validate();
        showHandles = GUILayout.Toggle(showHandles, "Scene handles", EditorStyles.toolbarButton, GUILayout.Width(100f));
        GUI.enabled = asset != null && Application.isPlaying;
        if (GUILayout.Button("Preview full", EditorStyles.toolbarButton, GUILayout.Width(84f)))
            CutscenePlayer.PlayFull(asset, new Vector3(0f, 900f, 0f));
        if (GUILayout.Button("Preview mini", EditorStyles.toolbarButton, GUILayout.Width(84f)))
            CutscenePlayer.PlayOverlay(asset);
        GUI.enabled = true;
        GUILayout.FlexibleSpace();
        if (!Application.isPlaying)
            GUILayout.Label("Enter Play Mode to preview", EditorStyles.miniLabel);
        EditorGUILayout.EndHorizontal();
    }

    void CreateNew()
    {
        string path = EditorUtility.SaveFilePanelInProject("New cutscene", "New Cutscene", "asset", "Where to save the cutscene", "Assets/Cutscenes");
        if (string.IsNullOrEmpty(path))
            return;
        CutsceneAsset made = CreateInstance<CutsceneAsset>();
        made.title = System.IO.Path.GetFileNameWithoutExtension(path);
        AssetDatabase.CreateAsset(made, path);
        AssetDatabase.SaveAssets();
        asset = made;
        selected = -1;
        Selection.activeObject = made;
    }

    void DrawStage()
    {
        asset.title = EditorGUILayout.TextField("Title", asset.title);
        asset.background = (Sprite)EditorGUILayout.ObjectField("Background", asset.background, typeof(Sprite), false);
        asset.backgroundOffset = EditorGUILayout.Vector2Field("Background offset", asset.backgroundOffset);
        asset.backgroundScale = EditorGUILayout.FloatField("Background scale", asset.backgroundScale);
        asset.backgroundColor = EditorGUILayout.ColorField("Colour behind it", asset.backgroundColor);
        asset.cameraSize = EditorGUILayout.FloatField("Camera size", asset.cameraSize);
        asset.cameraStart = EditorGUILayout.Vector2Field("Camera start", asset.cameraStart);
        asset.skippable = EditorGUILayout.Toggle("Can be skipped", asset.skippable);
        asset.pausePlayer = EditorGUILayout.Toggle(new GUIContent("Freeze the player", "For mini cutscenes that play over the game"), asset.pausePlayer);
    }

    void DrawActors()
    {
        for (int i = 0; i < asset.actors.Count; i++)
        {
            CutsceneActor a = asset.actors[i];
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.BeginHorizontal();
            a.id = EditorGUILayout.TextField("Id", a.id);
            if (GUILayout.Button("x", GUILayout.Width(22f)))
            {
                asset.actors.RemoveAt(i);
                GUIUtility.ExitGUI();
            }
            EditorGUILayout.EndHorizontal();
            a.displayName = EditorGUILayout.TextField("Name shown", a.displayName);
            a.nameColor = EditorGUILayout.ColorField("Name colour", a.nameColor);
            a.voiceOnly = EditorGUILayout.Toggle("Voice only (off screen)", a.voiceOnly);
            if (!a.voiceOnly)
            {
                a.animations = (CharacterAnimations)EditorGUILayout.ObjectField("Animations", a.animations, typeof(CharacterAnimations), false);
                if (a.animations == null)
                    a.sprite = (Sprite)EditorGUILayout.ObjectField("Still picture", a.sprite, typeof(Sprite), false);
                a.start = EditorGUILayout.Vector2Field("Start spot", a.start);
                a.facing = EditorGUILayout.IntSlider("Faces (-1 left, 1 right)", a.facing == 0 ? 1 : a.facing, -1, 1);
                if (a.facing == 0) a.facing = 1;
                a.scale = EditorGUILayout.FloatField("Scale", a.scale);
                a.headHeight = EditorGUILayout.FloatField("Speech bubble height", a.headHeight);
                a.visibleAtStart = EditorGUILayout.Toggle("Visible at the start", a.visibleAtStart);
            }
            EditorGUILayout.EndVertical();
        }
        if (GUILayout.Button("+ Add actor"))
            asset.actors.Add(new CutsceneActor { id = "Actor" + (asset.actors.Count + 1), displayName = "Actor" });
    }

    //---------------------------------------------------------------------------------------------------------------

    string Summary(CutsceneStep s)
    {
        string who = string.IsNullOrEmpty(s.actor) ? "" : s.actor + " ";
        switch (s.kind)
        {
            case StepKind.Say: return who + "\"" + Short(s.text, 44) + "\"";
            case StepKind.Move: return who + "walks to (" + s.position.x.ToString("0.#") + ", " + s.position.y.ToString("0.#") + ")";
            case StepKind.Pose: return who + (string.IsNullOrEmpty(s.animation) ? "Idle" : s.animation);
            case StepKind.Face: return who + (s.facing >= 0 ? "faces right" : "faces left");
            case StepKind.Wait: return s.seconds > 0f ? s.seconds + " s" : "until everything running is done";
            case StepKind.Show: return who + "appears";
            case StepKind.Hide: return who + "leaves";
            case StepKind.Camera: return "to (" + s.position.x.ToString("0.#") + ", " + s.position.y.ToString("0.#") + ") over " + s.seconds + " s";
            case StepKind.Fade: return s.flagValue ? "to black" : "from black";
            case StepKind.Effect: return (string.IsNullOrEmpty(s.animation) ? "puff" : s.animation) + " " + Short(s.text, 24);
            case StepKind.Caption: return Short(s.text, 40);
            case StepKind.Choice: return s.choices.Count + " options";
            case StepKind.Label: return s.label;
            case StepKind.Jump: return "go to " + s.label;
            case StepKind.SetFlag: return s.flag + " = " + s.flagValue;
        }
        return "";
    }

    static string Short(string text, int max)
    {
        if (string.IsNullOrEmpty(text)) return "";
        text = text.Replace("\n", " ");
        return text.Length > max ? text.Substring(0, max) + "..." : text;
    }

    void DrawSteps()
    {
        for (int i = 0; i < asset.steps.Count; i++)
        {
            CutsceneStep s = asset.steps[i];
            bool open = selected == i;
            Color old = GUI.backgroundColor;
            GUI.backgroundColor = kindColors[Mathf.Clamp((int)s.kind, 0, kindColors.Length - 1)];
            EditorGUILayout.BeginVertical("box");
            GUI.backgroundColor = old;

            EditorGUILayout.BeginHorizontal();
            string head = (i + 1).ToString("00") + "  " + s.kind + "  " + Summary(s) + (s.wait ? "" : "  (together)");
            if (GUILayout.Button(head, open ? EditorStyles.boldLabel : EditorStyles.label))
                {
                    selected = open ? -1 : i;
                    DropTextState();
                }
            if (GUILayout.Button("\u25B2", GUILayout.Width(24f)) && i > 0)
                Swap(i, i - 1);
            if (GUILayout.Button("\u25BC", GUILayout.Width(24f)) && i < asset.steps.Count - 1)
                Swap(i, i + 1);
            if (GUILayout.Button(new GUIContent("+", "Insert a new empty line after this step (same speaker)"), GUILayout.Width(24f)))
            {
                Undo.RecordObject(asset, "Insert Step");
                CutsceneStep fresh = new CutsceneStep { kind = s.kind == StepKind.Say ? StepKind.Say : StepKind.Say, actor = s.actor, text = "..." };
                if (s.kind != StepKind.Say && asset.actors.Count > 0)
                    fresh.actor = asset.actors[0].id;
                asset.steps.Insert(i + 1, fresh);
                selected = i + 1;
                StructureChanged();
            }
            if (GUILayout.Button(new GUIContent("\u2398", "Duplicate this step"), GUILayout.Width(24f)))
            {
                Undo.RecordObject(asset, "Duplicate Step");
                asset.steps.Insert(i + 1, Clone(s));
                selected = i + 1;
                StructureChanged();
            }
            if (GUILayout.Button("x", GUILayout.Width(24f)))
            {
                Undo.RecordObject(asset, "Delete Step");
                asset.steps.RemoveAt(i);
                selected = -1;
                StructureChanged();
            }
            EditorGUILayout.EndHorizontal();

            if (open)
                DrawStepFields(s);
            EditorGUILayout.EndVertical();
        }
    }

    void Swap(int a, int b)
    {
        CutsceneStep t = asset.steps[a];
        asset.steps[a] = asset.steps[b];
        asset.steps[b] = t;
        if (selected == a) selected = b;
        else if (selected == b) selected = a;
        StructureChanged();
    }

    //IMGUI keeps a text box's half-typed contents by position, so after the list changes shape a focused box would
    //show (and write back) the text of whichever step used to be there. Dropping focus first stops that.
    void StructureChanged()
    {
        DropTextState();
        EditorUtility.SetDirty(asset);
        GUIUtility.ExitGUI();
    }

    static void DropTextState()
    {
        GUI.FocusControl(null);
        GUIUtility.keyboardControl = 0;
        EditorGUIUtility.editingTextField = false;
    }

    static CutsceneStep Clone(CutsceneStep s)
    {
        CutsceneStep copy = JsonUtility.FromJson<CutsceneStep>(JsonUtility.ToJson(s));
        copy.choices = new List<CutsceneChoice>();
        foreach (CutsceneChoice c in s.choices)
            copy.choices.Add(new CutsceneChoice { text = c.text, gotoLabel = c.gotoLabel, setFlag = c.setFlag });
        return copy;
    }

    string[] ActorIds()
    {
        List<string> ids = new List<string> { "(narrator)" };
        foreach (CutsceneActor a in asset.actors)
            ids.Add(a.id);
        return ids.ToArray();
    }

    void ActorField(CutsceneStep s, string label = "Who")
    {
        string[] ids = ActorIds();
        int index = Mathf.Max(0, Array.IndexOf(ids, s.actor));
        index = EditorGUILayout.Popup(label, index, ids);
        s.actor = index == 0 ? "" : ids[index];
    }

    void DrawStepFields(CutsceneStep s)
    {
        //Text boxes get their identity from how many controls came before them, so every step's box would share one identity
        //and inherit the half-typed text of whichever step was open before. Burning a step-specific number of ids first
        //gives each step's boxes an identity of their own.
        int burn = (System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(s) & 0x7ff) + 1;
        for (int b = 0; b < burn; b++)
            GUIUtility.GetControlID(FocusType.Passive);

        s.kind = (StepKind)EditorGUILayout.EnumPopup("What happens", s.kind);
        switch (s.kind)
        {
            case StepKind.Say:
                ActorField(s, "Who speaks");
                s.text = EditorGUILayout.TextArea(s.text, GUILayout.MinHeight(48f));
                s.seconds = EditorGUILayout.FloatField(new GUIContent("Auto-continue after (s)", "0 = wait for a button press"), s.seconds);
                break;
            case StepKind.Move:
                ActorField(s);
                s.position = EditorGUILayout.Vector2Field("Walk to", s.position);
                s.seconds = EditorGUILayout.FloatField(new GUIContent("Takes (s)", "0 = walk at a normal pace"), s.seconds);
                s.animation = EditorGUILayout.TextField(new GUIContent("Animation", "Empty = Run"), s.animation);
                s.facing = EditorGUILayout.IntSlider(new GUIContent("Face at the end", "0 = keep"), s.facing, -1, 1);
                break;
            case StepKind.Pose:
                ActorField(s);
                s.animation = AnimPopup(s.animation);
                s.seconds = EditorGUILayout.FloatField("Hold for (s)", s.seconds);
                s.facing = EditorGUILayout.IntSlider(new GUIContent("Face", "0 = keep"), s.facing, -1, 1);
                break;
            case StepKind.Face:
                ActorField(s);
                s.facing = EditorGUILayout.IntSlider("Face (-1 left, 1 right)", s.facing, -1, 1);
                break;
            case StepKind.Wait:
                s.seconds = EditorGUILayout.FloatField(new GUIContent("Seconds", "0 = wait until the steps running together have finished"), s.seconds);
                break;
            case StepKind.Show:
            case StepKind.Hide:
                ActorField(s);
                if (s.kind == StepKind.Show)
                {
                    s.atPosition = EditorGUILayout.Toggle("At a new spot", s.atPosition);
                    if (s.atPosition)
                        s.position = EditorGUILayout.Vector2Field("Spot", s.position);
                    s.facing = EditorGUILayout.IntSlider(new GUIContent("Face", "0 = keep"), s.facing, -1, 1);
                }
                break;
            case StepKind.Camera:
                s.position = EditorGUILayout.Vector2Field("Move to", s.position);
                s.size = EditorGUILayout.FloatField(new GUIContent("Camera size", "0 = keep"), s.size);
                s.seconds = EditorGUILayout.FloatField("Takes (s)", s.seconds);
                break;
            case StepKind.Fade:
                s.flagValue = EditorGUILayout.Toggle("To black (off = from black)", s.flagValue);
                s.seconds = EditorGUILayout.FloatField("Takes (s)", s.seconds);
                break;
            case StepKind.Effect:
                s.animation = EditorGUILayout.TextField(new GUIContent("Effect", "puff, text or shake"), s.animation);
                s.position = EditorGUILayout.Vector2Field("Where", s.position);
                s.text = EditorGUILayout.TextField("Text (for text)", s.text);
                s.seconds = EditorGUILayout.FloatField("Lasts (s)", s.seconds);
                break;
            case StepKind.Caption:
                s.text = EditorGUILayout.TextField("Text", s.text);
                s.seconds = EditorGUILayout.FloatField("Shown for (s)", s.seconds);
                break;
            case StepKind.Choice:
                s.text = EditorGUILayout.TextField("Question / prompt", s.text);
                DrawChoices(s);
                break;
            case StepKind.Label:
                s.label = EditorGUILayout.TextField("Label name", s.label);
                break;
            case StepKind.Jump:
                s.label = EditorGUILayout.TextField("Go to label", s.label);
                break;
            case StepKind.SetFlag:
                s.flag = EditorGUILayout.TextField("Flag", s.flag);
                s.flagValue = EditorGUILayout.Toggle("Value", s.flagValue);
                break;
        }
        if (s.kind != StepKind.Label && s.kind != StepKind.Jump && s.kind != StepKind.SetFlag && s.kind != StepKind.End && s.kind != StepKind.Choice)
            s.wait = EditorGUILayout.Toggle(new GUIContent("Wait for it to finish", "Off = it happens while the next steps start (walking while talking)"), s.wait);
        s.condition = EditorGUILayout.TextField(new GUIContent("Only if flag", "Leave empty to always run. ! in front = only when NOT set"), s.condition);
        s.note = EditorGUILayout.TextField("Note", s.note);
    }

    static string AnimPopup(string current)
    {
        string[] names = Enum.GetNames(typeof(AnimState));
        int index = Mathf.Max(0, Array.IndexOf(names, string.IsNullOrEmpty(current) ? "Idle" : current));
        return names[EditorGUILayout.Popup("Animation", index, names)];
    }

    void DrawChoices(CutsceneStep s)
    {
        for (int i = 0; i < s.choices.Count; i++)
        {
            CutsceneChoice c = s.choices[i];
            EditorGUILayout.BeginVertical("helpbox");
            EditorGUILayout.BeginHorizontal();
            c.text = EditorGUILayout.TextField("Steven says", c.text);
            if (GUILayout.Button("x", GUILayout.Width(22f)))
            {
                s.choices.RemoveAt(i);
                GUIUtility.ExitGUI();
            }
            EditorGUILayout.EndHorizontal();
            c.gotoLabel = LabelPopup("Then go to", c.gotoLabel);
            c.setFlag = EditorGUILayout.TextField("Set flag", c.setFlag);
            EditorGUILayout.EndVertical();
        }
        if (GUILayout.Button("+ Add option"))
            s.choices.Add(new CutsceneChoice { text = "New option" });
    }

    string LabelPopup(string label, string current)
    {
        List<string> labels = new List<string> { "(carry on)" };
        foreach (CutsceneStep step in asset.steps)
            if (step.kind == StepKind.Label && !string.IsNullOrEmpty(step.label))
                labels.Add(step.label);
        int index = Mathf.Max(0, labels.IndexOf(current));
        index = EditorGUILayout.Popup(label, index, labels.ToArray());
        return index == 0 ? "" : labels[index];
    }

    void DrawAddBar()
    {
        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("Add a step", EditorStyles.miniBoldLabel);
        EditorGUILayout.BeginHorizontal();
        foreach (StepKind kind in new[] { StepKind.Say, StepKind.Move, StepKind.Pose, StepKind.Wait, StepKind.Choice })
            if (GUILayout.Button(kind.ToString()))
                AddStep(kind);
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.BeginHorizontal();
        foreach (StepKind kind in new[] { StepKind.Show, StepKind.Hide, StepKind.Camera, StepKind.Fade, StepKind.Effect, StepKind.Caption })
            if (GUILayout.Button(kind.ToString()))
                AddStep(kind);
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.BeginHorizontal();
        foreach (StepKind kind in new[] { StepKind.Label, StepKind.Jump, StepKind.SetFlag, StepKind.Face, StepKind.End })
            if (GUILayout.Button(kind.ToString()))
                AddStep(kind);
        EditorGUILayout.EndHorizontal();
    }

    void AddStep(StepKind kind)
    {
        Undo.RecordObject(asset, "Add Step");
        CutsceneStep step = new CutsceneStep { kind = kind };
        if (kind == StepKind.Say) step.text = "...";
        if (kind == StepKind.Camera) step.seconds = 1f;
        if (kind == StepKind.Choice) { step.choices.Add(new CutsceneChoice { text = "Option 1" }); step.choices.Add(new CutsceneChoice { text = "Option 2" }); }
        if (asset.actors.Count > 0 && (kind == StepKind.Say || kind == StepKind.Move || kind == StepKind.Pose))
            step.actor = asset.actors[0].id;
        int at = selected >= 0 && selected < asset.steps.Count ? selected + 1 : asset.steps.Count;
        asset.steps.Insert(at, step);
        selected = at;
        DropTextState();
        EditorUtility.SetDirty(asset);
    }

    //---------------------------------------------------------------------------------------------------------------

    void Validate()
    {
        problems.Clear();
        HashSet<string> ids = new HashSet<string>();
        foreach (CutsceneActor a in asset.actors)
            if (!ids.Add(a.id))
                problems.Add("Two actors are called '" + a.id + "'.");
        for (int i = 0; i < asset.steps.Count; i++)
        {
            CutsceneStep s = asset.steps[i];
            string at = "Step " + (i + 1) + " (" + s.kind + "): ";
            if (!string.IsNullOrEmpty(s.actor) && asset.FindActor(s.actor) == null)
                problems.Add(at + "there is no actor called '" + s.actor + "'.");
            if (s.kind == StepKind.Jump && asset.FindLabel(s.label) < 0)
                problems.Add(at + "no label called '" + s.label + "'.");
            if (s.kind == StepKind.Choice)
            {
                if (s.choices.Count == 0)
                    problems.Add(at + "has no options, so it would wait forever.");
                foreach (CutsceneChoice c in s.choices)
                    if (!string.IsNullOrEmpty(c.gotoLabel) && asset.FindLabel(c.gotoLabel) < 0)
                        problems.Add(at + "option '" + c.text + "' goes to a missing label '" + c.gotoLabel + "'.");
            }
            if (s.kind == StepKind.Say && string.IsNullOrWhiteSpace(s.text))
                problems.Add(at + "has no text.");
            if ((s.kind == StepKind.Move || s.kind == StepKind.Pose) && string.IsNullOrEmpty(s.actor))
                problems.Add(at + "needs an actor.");
            if (s.kind == StepKind.Label && string.IsNullOrEmpty(s.label))
                problems.Add(at + "needs a name.");
        }
        if (problems.Count == 0)
            problems.Add("No problems found.");
    }

    //---------------------------------------------------------------------------------------------------------------
    // handles in the Scene view: stage space is shown around the world origin

    void OnScene(SceneView view)
    {
        if (asset == null || !showHandles)
            return;
        Handles.color = new Color(1f, 0.85f, 0.28f, 0.8f);
        float h = asset.cameraSize, w = h * 16f / 9f;
        Vector2 c = asset.cameraStart;
        Handles.DrawSolidRectangleWithOutline(new Rect(c.x - w, c.y - h, w * 2f, h * 2f), Color.clear, new Color(1f, 0.85f, 0.28f, 0.9f));
        Handles.Label(new Vector3(c.x - w, c.y + h + 0.1f), "Camera at the start  (stage space, around the world origin)");

        EditorGUI.BeginChangeCheck();
        Undo.RecordObject(asset, "Move Cutscene Handle");
        foreach (CutsceneActor a in asset.actors)
        {
            if (a.voiceOnly)
                continue;
            Handles.color = a.nameColor;
            Vector3 moved = Handles.FreeMoveHandle(a.start, 0.22f, Vector3.zero, Handles.CircleHandleCap);
            a.start = new Vector2(moved.x, moved.y);
            Handles.Label(a.start + Vector2.up * 0.4f, a.displayName + " (start)");
        }
        for (int i = 0; i < asset.steps.Count; i++)
        {
            CutsceneStep s = asset.steps[i];
            if (s.kind != StepKind.Move && s.kind != StepKind.Camera && !(s.kind == StepKind.Show && s.atPosition) && s.kind != StepKind.Effect)
                continue;
            Handles.color = kindColors[(int)s.kind];
            Vector3 moved = Handles.FreeMoveHandle(s.position, 0.16f, Vector3.zero, Handles.RectangleHandleCap);
            s.position = new Vector2(moved.x, moved.y);
            Handles.Label(s.position + Vector2.up * 0.3f, (i + 1) + " " + s.kind + " " + s.actor);
        }
        if (EditorGUI.EndChangeCheck())
        {
            EditorUtility.SetDirty(asset);
            Repaint();
        }
    }

}
