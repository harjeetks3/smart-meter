// Deterministic builder for the first MeterLens implementation slice.
//
// Derives Assets/Scenes/MeterLensScene.unity from the untouched SampleScene baseline, generates
// the sprites, materials, meshes, fixture asset and prefabs (marker, tether, placement toolbar,
// Instrument Plate) in code from the design tokens, then wires the scene systems. Re-running the
// menu item regenerates everything. SampleScene is opened as a copy only and never saved.
//
// Layout numbers come from docs/meterlens/exports/v001 (1 mm = 1.5 px) and DESIGN_TOKENS.md.
// Canvas units are millimetres (Canvas localScale 0.001).

using System.IO;
using System.Linq;
using Oculus.Interaction;
using Oculus.Interaction.Grab;
using Oculus.Interaction.GrabAPI;
using Oculus.Interaction.HandGrab;
using Oculus.Interaction.Surfaces;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MeterLens.EditorTools
{
    public static class MeterLensSceneBuilder
    {
        public const string BaselineScenePath = "Assets/Scenes/SampleScene.unity";
        public const string ScenePath = "Assets/Scenes/MeterLensScene.unity";
        private const string PrefabDir = "Assets/Prefabs/MeterLens";
        private const string MaterialDir = "Assets/Materials/MeterLens";
        private const string TextureDir = "Assets/Textures/MeterLens";
        private const string MeshDir = "Assets/Meshes/MeterLens";
        private const string DataDir = "Assets/Data/MeterLens";
        private const string FixturePath = DataDir + "/SimulatedFixture_Default.asset";
        private const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";

        private const float W = MeterLensDesignTokens.PanelWidth * 1000f;   // 600 mm
        private const float H = MeterLensDesignTokens.PanelHeight * 1000f;  // 420 mm
        private const float Pad = 24f;
        private const float Gap = 16f;
        private const float Corner = 12f;
        private const float ButtonCorner = 6f;
        private const float BorderPx4 = 4f; // outline sprite stroke used at 12 mm radius -> 1.5 mm
        private const float SpriteRadiusPx = 32f;

        private class Sprites
        {
            public Sprite Fill;
            public Sprite Outline4;
            public Sprite Outline8;
            public Texture2D Dash;
        }

        private class Mats
        {
            public Material MarkerUnlit, TetherSolid, TetherDashed, TetherNode;
            public Material PlateOpaque, PlateTransparent, RailOpaque, RailTransparent;
        }

        // ------------------------------------------------------------------ menu items

        [MenuItem("MeterLens/1. Import TMP Essential Resources")]
        public static void ImportTmpEssentials()
        {
            if (TmpReady())
            {
                Debug.Log("[MeterLens] TMP Essential Resources already imported.");
                return;
            }
            string pkg = Directory.GetDirectories("Library/PackageCache", "com.unity.ugui@*")
                .Select(d => Path.Combine(d, "Package Resources", "TMP Essential Resources.unitypackage"))
                .FirstOrDefault(File.Exists);
            if (pkg == null)
            {
                Debug.LogError("[MeterLens] TMP Essential Resources.unitypackage not found in Library/PackageCache/com.unity.ugui@*.");
                return;
            }
            Debug.Log($"[MeterLens] Importing {pkg}");
            AssetDatabase.ImportPackage(pkg, false);
            AssetDatabase.Refresh();
        }

        private static bool TmpReady()
        {
            return AssetDatabase.LoadAssetAtPath<TMP_Settings>(TmpSettingsPath) != null && TMP_Settings.defaultFontAsset != null;
        }

        [MenuItem("MeterLens/2. Build MeterLens Scene (from SampleScene)")]
        public static void BuildAll()
        {
            if (!TmpReady())
            {
                Debug.LogError("[MeterLens] Import TMP Essential Resources first (MeterLens > 1. Import TMP Essential Resources).");
                return;
            }
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("[MeterLens] Exit Play Mode before building.");
                return;
            }
            Scene active = SceneManager.GetActiveScene();
            if (active.isDirty)
            {
                Debug.LogError($"[MeterLens] Scene '{active.name}' has unsaved changes. Save or discard them first; the builder never saves the baseline for you.");
                return;
            }
            // Never rebuild the scene that is currently open: the copy step deletes it first.
            // Opening the baseline is read-only here; it is never saved.
            if (active.path == ScenePath)
            {
                EditorSceneManager.OpenScene(BaselineScenePath, OpenSceneMode.Single);
            }

            foreach (var dir in new[] { PrefabDir, MaterialDir, TextureDir, MeshDir, DataDir }) EnsureFolder(dir);

            // Fresh copy of the baseline every time so the result is deterministic.
            if (File.Exists(ScenePath)) AssetDatabase.DeleteAsset(ScenePath);
            if (!AssetDatabase.CopyAsset(BaselineScenePath, ScenePath))
            {
                Debug.LogError("[MeterLens] Could not copy SampleScene to MeterLensScene.");
                return;
            }
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // Assets are created/loaded only after the scene switch: OpenScene(Single) unloads
            // unreferenced assets, which would leave earlier-loaded references pointing at dead objects.
            Sprites sprites = BuildSprites();
            Mats mats = BuildMaterials(sprites.Dash);
            SimulatedMeterFixture fixture = BuildFixture();

            MeterMarkerRing markerPrefab = BuildMarkerPrefab(mats);
            SpatialTether tetherPrefab = BuildTetherPrefab(mats);
            PlacementToolbar toolbarPrefab = BuildToolbarPrefab(sprites);
            InstrumentPlatePanel panelPrefab = BuildPanelPrefab(sprites, mats);

            BuildSceneObjects(fixture, markerPrefab, panelPrefab, tetherPrefab, toolbarPrefab);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            UpdateBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[MeterLens] Built {ScenePath} from {BaselineScenePath}. Prefabs in {PrefabDir}, fixture {FixturePath}. " +
                      "SampleScene was not modified.");
        }

        // ------------------------------------------------------------------ assets

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static Sprites BuildSprites()
        {
            var s = new Sprites
            {
                Fill = RoundedSprite(TextureDir + "/RoundedFill.png", 0f),
                Outline4 = RoundedSprite(TextureDir + "/RoundedOutline4.png", 4f),
                Outline8 = RoundedSprite(TextureDir + "/RoundedOutline8.png", 8f),
                Dash = DashTexture(TextureDir + "/TetherDash.png")
            };
            return s;
        }

        /// <summary>128 px rounded rect with a 32 px radius, 40 px 9-slice border, 1 px per unit.</summary>
        private static Sprite RoundedSprite(string path, float strokePx)
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = size * 0.5f;
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f - half, y + 0.5f - half);
                    float d = SdRoundedBox(p, new Vector2(half - 1f, half - 1f), SpriteRadiusPx);
                    float a;
                    if (strokePx <= 0f)
                    {
                        a = Mathf.Clamp01(0.5f - d);
                    }
                    else
                    {
                        float band = Mathf.Abs(d + strokePx * 0.5f) - strokePx * 0.5f;
                        a = Mathf.Clamp01(0.5f - band);
                    }
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            // Must match the Canvas reference (100) so Image.pixelsPerUnit resolves to 1 and the
            // 9-slice border is divided by pixelsPerUnitMultiplier alone. At 1 PPU the border works
            // out ~100x too large, slicing degenerates into a stretch, and rounded rectangles render
            // as ellipses with grossly thick edges.
            ti.spritePixelsPerUnit = 100f;
            ti.spriteBorder = new Vector4(40f, 40f, 40f, 40f);
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.filterMode = FilterMode.Bilinear;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static float SdRoundedBox(Vector2 p, Vector2 b, float r)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - b + Vector2.one * r;
            return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
        }

        private static Texture2D DashTexture(string path)
        {
            const int w = 32, h = 4;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = x < 17 ? Color.white : new Color(1f, 1f, 1f, 0f); // 14:12 dash ratio
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Default;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.wrapModeU = TextureWrapMode.Repeat;
            ti.wrapModeV = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Mats BuildMaterials(Texture2D dash)
        {
            return new Mats
            {
                MarkerUnlit = Unlit("MeterLens_Marker_Unlit", Color.white, null),
                TetherSolid = Unlit("MeterLens_Tether_Solid", Color.white, null),
                TetherDashed = Unlit("MeterLens_Tether_Dashed", Color.white, dash),
                TetherNode = Unlit("MeterLens_Tether_Node", Color.white, null),
                PlateOpaque = Lit("MeterLens_Plate_Opaque", MeterLensDesignTokens.SurfacePanel, false),
                PlateTransparent = Lit("MeterLens_Plate_Transparent", MeterLensDesignTokens.SurfacePanel, true),
                RailOpaque = Lit("MeterLens_Rail_Opaque", MeterLensDesignTokens.SurfaceCard, false),
                RailTransparent = Lit("MeterLens_Rail_Transparent", MeterLensDesignTokens.SurfaceCard, true),
            };
        }

        private static Material Unlit(string name, Color color, Texture tex)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = name };
            m.SetColor("_BaseColor", color);
            if (tex != null) m.SetTexture("_BaseMap", tex);
            MakeTransparent(m);
            m.SetFloat("_Cull", (float)CullMode.Off);
            return SaveMaterial(m);
        }

        private static Material Lit(string name, Color color, bool transparent)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", 0.25f);
            m.SetFloat("_Metallic", 0f);
            if (transparent) MakeTransparent(m);
            return SaveMaterial(m);
        }

        private static void MakeTransparent(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_AlphaClip", 0f);
            m.DisableKeyword("_ALPHATEST_ON");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        private static Material SaveMaterial(Material m)
        {
            string path = $"{MaterialDir}/{m.name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                existing.CopyPropertiesFromMaterial(m);
                existing.shader = m.shader;
                existing.renderQueue = m.renderQueue;
                EditorUtility.SetDirty(existing);
                Object.DestroyImmediate(m);
                return existing;
            }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static Mesh SaveMesh(Mesh mesh, string name)
        {
            string path = $"{MeshDir}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                existing.Clear();
                existing.SetVertices(mesh.vertices);
                existing.SetNormals(mesh.normals);
                existing.SetTriangles(mesh.triangles, 0);
                existing.RecalculateBounds();
                EditorUtility.SetDirty(existing);
                Object.DestroyImmediate(mesh);
                return existing;
            }
            mesh.name = name;
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static SimulatedMeterFixture BuildFixture()
        {
            var existing = AssetDatabase.LoadAssetAtPath<SimulatedMeterFixture>(FixturePath);
            if (existing != null) return existing;
            var f = ScriptableObject.CreateInstance<SimulatedMeterFixture>();
            AssetDatabase.CreateAsset(f, FixturePath);
            return f;
        }

        // ------------------------------------------------------------------ prefabs

        private static T SavePrefab<T>(GameObject go, string name) where T : Component
        {
            string path = $"{PrefabDir}/{name}.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab.GetComponent<T>();
        }

        private static MeterMarkerRing BuildMarkerPrefab(Mats mats)
        {
            var go = new GameObject("MeterMarker");
            var ring = go.AddComponent<MeterMarkerRing>();
            var so = new SerializedObject(ring);
            so.FindProperty("unlitMaterial").objectReferenceValue = mats.MarkerUnlit;
            so.ApplyModifiedPropertiesWithoutUndo();
            return SavePrefab<MeterMarkerRing>(go, "MeterMarker");
        }

        private static SpatialTether BuildTetherPrefab(Mats mats)
        {
            var go = new GameObject("SpatialTether");
            var tether = go.AddComponent<SpatialTether>();
            var so = new SerializedObject(tether);
            so.FindProperty("solidLineMaterial").objectReferenceValue = mats.TetherSolid;
            so.FindProperty("dashedLineMaterial").objectReferenceValue = mats.TetherDashed;
            so.FindProperty("nodeMaterial").objectReferenceValue = mats.TetherNode;
            so.ApplyModifiedPropertiesWithoutUndo();
            return SavePrefab<SpatialTether>(go, "SpatialTether");
        }

        private static PlacementToolbar BuildToolbarPrefab(Sprites s)
        {
            const float tw = 600f, th = 176f;
            var root = new GameObject("PlacementToolbar");
            var toolbar = root.AddComponent<PlacementToolbar>();

            RectTransform canvasRt = WorldCanvas(root.transform, "Canvas", tw, th, 0f, out Canvas canvas);
            AddCanvasRayInput(canvas.gameObject, tw, th);

            Fill(Stretch(canvasRt, "Background"), s.Fill, MeterLensDesignTokens.SurfacePanel, Corner);
            Fill(Stretch(canvasRt, "Border"), s.Outline4, MeterLensDesignTokens.BorderStructural, Corner);

            toolbar.instructionText = Text(canvasRt, "Instruction", PlacementToolbar.DefaultInstruction, 16.7f,
                MeterLensDesignTokens.TextPrimary, TextAlignmentOptions.Left, false, Pad, 16f, tw - 2 * Pad, 24f);

            float y1 = 52f, bw = 84f, x = Pad;
            toolbar.leftButton = Button(canvasRt, "Left", "← Left", x, y1, bw, 48f, ButtonStyle.Secondary, s).Button; x += bw + 8f;
            toolbar.rightButton = Button(canvasRt, "Right", "Right →", x, y1, bw, 48f, ButtonStyle.Secondary, s).Button; x += bw + 8f;
            toolbar.raiseButton = Button(canvasRt, "Raise", "Raise", x, y1, bw, 48f, ButtonStyle.Secondary, s).Button; x += bw + 8f;
            toolbar.lowerButton = Button(canvasRt, "Lower", "Lower", x, y1, bw, 48f, ButtonStyle.Secondary, s).Button; x += bw + 8f;
            toolbar.nearerButton = Button(canvasRt, "Nearer", "Nearer", x, y1, bw, 48f, ButtonStyle.Secondary, s).Button; x += bw + 8f;
            toolbar.furtherButton = Button(canvasRt, "Further", "Further", x, y1, bw, 48f, ButtonStyle.Secondary, s).Button;

            float y2 = 108f;
            toolbar.footnoteText = Text(canvasRt, "Footnote", "5 cm steps · marker 0.05 m", 10f,
                MeterLensDesignTokens.TextSecondary, TextAlignmentOptions.Left, false, Pad, y2, 290f, 48f, wrap: true);
            toolbar.cancelButton = Button(canvasRt, "Cancel", "Cancel", 336f, y2, 100f, 48f, ButtonStyle.Secondary, s).Button;
            toolbar.confirmButton = Button(canvasRt, "Confirm", "Confirm", 444f, y2, 132f, 48f, ButtonStyle.Primary, s).Button;

            return SavePrefab<PlacementToolbar>(root, "PlacementToolbar");
        }

        private static InstrumentPlatePanel BuildPanelPrefab(Sprites s, Mats mats)
        {
            float wM = MeterLensDesignTokens.PanelWidth, hM = MeterLensDesignTokens.PanelHeight;
            float tM = MeterLensDesignTokens.PanelThickness, rM = MeterLensDesignTokens.PanelCornerRadius;

            var root = new GameObject("InstrumentPlatePanel");
            var panel = root.AddComponent<InstrumentPlatePanel>();
            panel.plateOpaqueMaterial = mats.PlateOpaque;
            panel.plateTransparentMaterial = mats.PlateTransparent;
            panel.railOpaqueMaterial = mats.RailOpaque;
            panel.railTransparentMaterial = mats.RailTransparent;

            // ---- 3D plate backing ----
            var plate = MeshChild(root.transform, "PlateBacking", SaveMesh(MeterLensMeshes.RoundedBox(wM, hM, tM, rM, 8), "PlateBacking"), mats.PlateOpaque);
            panel.plateRenderer = plate.GetComponent<MeshRenderer>();

            // ---- Rail: 120 x 32 x 16 mm hanging from the top edge, proud of the front face ----
            float railW = MeterLensDesignTokens.RailWidth, railH = MeterLensDesignTokens.RailHeight, railD = MeterLensDesignTokens.RailDepth;
            var rail = MeshChild(root.transform, "TopRail", SaveMesh(MeterLensMeshes.RoundedBox(railW, railH, railD, MeterLensDesignTokens.ButtonCornerRadius, 5), "TopRail"), mats.RailOpaque);
            rail.transform.localPosition = new Vector3(0f, hM * 0.5f - railH * 0.5f, -(tM * 0.5f + railD * 0.5f));
            panel.railRenderer = rail.GetComponent<MeshRenderer>();

            var rb = rail.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            var railCollider = rail.AddComponent<BoxCollider>();
            railCollider.isTrigger = true;
            railCollider.size = new Vector3(railW, railH, MeterLensDesignTokens.RailCaptureDepth);
            railCollider.center = new Vector3(0f, 0f, -(MeterLensDesignTokens.RailCaptureDepth - railD) * 0.5f);

            var transformer = rail.AddComponent<PanelRailTransformer>();
            var grabbable = rail.AddComponent<Grabbable>();
            grabbable.InjectOptionalTargetTransform(root.transform);
            grabbable.InjectOptionalRigidbody(rb);
            grabbable.InjectOptionalOneGrabTransformer(transformer);
            grabbable.InjectOptionalThrowWhenUnselected(false);
            grabbable.InjectOptionalKinematicWhileSelected(true);
            panel.railGrabbable = grabbable;
            panel.railTransformer = transformer;

            var railInteractables = new GameObject("RailInteractables");
            railInteractables.transform.SetParent(rail.transform, false);
            var grabInteractable = railInteractables.AddComponent<GrabInteractable>();
            grabInteractable.InjectAllGrabInteractable(rb);
            grabInteractable.InjectOptionalPointableElement(grabbable);
            var handGrab = railInteractables.AddComponent<HandGrabInteractable>();
            handGrab.InjectAllHandGrabInteractable(GrabTypeFlags.Pinch | GrabTypeFlags.Palm, rb, GrabbingRule.DefaultPinchRule, GrabbingRule.DefaultPalmRule);
            handGrab.InjectOptionalPointableElement(grabbable);
            var moveFromTarget = railInteractables.AddComponent<MoveFromTargetProvider>();
            panel.railRayInteractable = AddRayInteractable(railInteractables, railCollider, grabbable, moveFromTarget, 10);
            panel.railGrabInteractables = new Behaviour[] { grabInteractable, handGrab };

            // Rail face: bar + "Move" label on a small non-interactive canvas.
            RectTransform railCanvasRt = WorldCanvas(rail.transform, "RailCanvas", railW * 1000f, railH * 1000f, -(railD * 0.5f + 0.0005f), out Canvas railCanvas);
            panel.railCanvasGroup = railCanvas.gameObject.AddComponent<CanvasGroup>();
            panel.railCanvasGroup.interactable = false;
            panel.railCanvasGroup.blocksRaycasts = false;
            var barRt = Rect(railCanvasRt, "Bar", 25f, 15f, 32f, 2f);
            panel.railBar = barRt.gameObject.AddComponent<Image>();
            panel.railBar.color = MeterLensDesignTokens.TextSecondary;
            panel.railBar.raycastTarget = false;
            panel.railLabel = Text(railCanvasRt, "Label", "Move", 12f, MeterLensDesignTokens.TextSecondary, TextAlignmentOptions.Left, true, 61f, 6f, 56f, 20f);

            // ---- Main canvas, 600 x 420 mm, 0.5 mm in front of the plate face ----
            RectTransform c = WorldCanvas(root.transform, "Canvas", W, H, -(tM * 0.5f + 0.0005f), out Canvas canvas);
            panel.canvas = canvas;
            panel.canvasGroup = canvas.gameObject.AddComponent<CanvasGroup>();
            panel.canvasRayInteractable = AddCanvasRayInput(canvas.gameObject, W, H);

            panel.plateBorder = Fill(Stretch(c, "PlateBorder"), s.Outline4, MeterLensDesignTokens.StatusSimulated, Corner);

            // Header (top 37 mm clears the rail).
            float yHeader = 37f, hHeader = 28f;
            panel.titleText = Text(c, "Title", "MeterLens", 16.7f, MeterLensDesignTokens.TextPrimary, TextAlignmentOptions.Left, true, Pad, yHeader, 96f, hHeader);
            var badge = Rect(c, "SourceBadge", 124f, yHeader + 2f, 168f, 24f);
            panel.sourceBadgeBorder = Fill(Stretch(badge, "Border"), s.Outline8, MeterLensDesignTokens.StatusSimulated, ButtonCorner);
            panel.sourceBadgeText = Text(badge, "Text", "SIMULATED · fixture", 12f, MeterLensDesignTokens.StatusSimulated, TextAlignmentOptions.Center, true, 0f, 0f, 168f, 24f);
            var dotRt = Rect(c, "StatusDot", W - Pad - 190f, yHeader + 8f, 12f, 12f);
            panel.statusDot = dotRt.gameObject.AddComponent<Image>();
            panel.statusDot.sprite = s.Fill;
            panel.statusDot.type = Image.Type.Sliced;
            panel.statusDot.pixelsPerUnitMultiplier = SpriteRadiusPx / 6f;
            panel.statusDot.color = MeterLensDesignTokens.TextSecondary;
            panel.statusDot.raycastTarget = false;
            panel.statusText = Text(c, "Status", "No live source", 16.7f, MeterLensDesignTokens.TextSecondary, TextAlignmentOptions.Right, false, W - Pad - 172f, yHeader, 172f, hHeader);

            // Ribbon: purple SIMULATED tag straddling the top-right edge.
            var ribbon = Rect(c, "SimulatedRibbon", W - 16f - 96f, -10f, 96f, 20f);
            panel.ribbonBackground = Fill(Stretch(ribbon, "Fill"), s.Fill, MeterLensDesignTokens.StatusSimulated, ButtonCorner);
            panel.ribbonText = Text(ribbon, "Text", "SIMULATED", 10f, MeterLensDesignTokens.SurfaceBase, TextAlignmentOptions.Center, true, 0f, 0f, 96f, 20f);

            // Content rows.
            float yContent = yHeader + hHeader + Gap;   // 81
            float hContent = 155f;
            float leftW = 344f, rightX = Pad + leftW + Gap, rightW = 192f;

            // Power column.
            float yBlock = yContent + (hContent - 108f) * 0.5f;
            panel.powerLabelText = Text(c, "PowerLabel", "Current power", 14f, MeterLensDesignTokens.TextSecondary, TextAlignmentOptions.Left, false, Pad, yBlock, leftW, 18f);
            // Fixed-width numeric region (export: min-width 260 px = 173 mm) so the unit does not
            // shift as the value changes; the unit sits one 8 mm gap after it.
            panel.powerValueText = Text(c, "PowerValue", "—", 44f, MeterLensDesignTokens.DataPower, TextAlignmentOptions.BottomLeft, true, Pad, yBlock + 26f, 173f, 48f);
            panel.powerUnitText = Text(c, "PowerUnit", "W", 21f, MeterLensDesignTokens.TextSecondary, TextAlignmentOptions.BottomLeft, false, Pad + 181f, yBlock + 26f, 60f, 44f);
            panel.directionText = Text(c, "Direction", "", 16.7f, MeterLensDesignTokens.TextPrimary, TextAlignmentOptions.Left, false, Pad, yBlock + 86f, leftW, 22f);

            // Totals column: two cards.
            float cardH = (hContent - 8f) * 0.5f;
            var importCard = Card(c, "ImportCard", rightX, yContent, rightW, cardH, s);
            panel.importLabelText = Text(importCard, "Label", "Imported total", 14f, MeterLensDesignTokens.TextSecondary, TextAlignmentOptions.Left, false, 16f, 14f, rightW - 32f, 18f);
            panel.importValueText = Text(importCard, "Value", "—", 20f, MeterLensDesignTokens.DataImport, TextAlignmentOptions.Left, true, 16f, 36f, rightW - 32f, 26f);
            var exportCard = Card(c, "ExportCard", rightX, yContent + cardH + 8f, rightW, cardH, s);
            panel.exportLabelText = Text(exportCard, "Label", "Exported total", 14f, MeterLensDesignTokens.TextSecondary, TextAlignmentOptions.Left, false, 16f, 14f, rightW - 32f, 18f);
            panel.exportValueText = Text(exportCard, "Value", "—", 20f, MeterLensDesignTokens.DataExport, TextAlignmentOptions.Left, true, 16f, 36f, rightW - 32f, 26f);

            // Sparkline card.
            float ySpark = yContent + hContent + Gap;   // 252
            var spark = Card(c, "SparklineCard", Pad, ySpark, W - 2 * Pad, 80f, s);
            panel.sparkTopLabel = Text(spark, "TopLabel", "800", 12f, MeterLensDesignTokens.TextSecondary, TextAlignmentOptions.TopRight, false, 11f, 8f, 43f, 14f);
            panel.sparkZeroLabel = Text(spark, "ZeroLabel", "0 W", 12f, MeterLensDesignTokens.TextSecondary, TextAlignmentOptions.BottomRight, false, 11f, 38f, 43f, 14f);
            var plotRt = Rect(spark, "Plot", 62f, 8f, W - 2 * Pad - 62f - 11f, 44f);
            panel.sparkline = plotRt.gameObject.AddComponent<UISparkline>();
            panel.sparkline.raycastTarget = false;
            panel.sparkline.color = MeterLensDesignTokens.DataPower;
            panel.sparkLabelText = Text(spark, "Label", "", 12f, MeterLensDesignTokens.TextSecondary, TextAlignmentOptions.Left, false, 11f, 60f, 260f, 14f);
            panel.sparkRangeText = Text(spark, "Range", "", 12f, MeterLensDesignTokens.TextSecondary, TextAlignmentOptions.Right, false, W - 2 * Pad - 11f - 260f, 60f, 260f, 14f);

            // Footer.
            float yFooter = ySpark + 80f + Gap;   // 348
            panel.expandButton = Button(c, "ExpandGraph", "Expand graph", Pad, yFooter, 140f, 48f, ButtonStyle.Disabled, s).Button;
            var move = Button(c, "Move", "Move", Pad + 148f, yFooter, 100f, 48f, ButtonStyle.Secondary, s);
            panel.moveButton = move.Button;
            panel.moveButtonBorder = move.Border;
            panel.moveButtonLabel = move.Label;
            panel.repositionButton = Button(c, "Reposition", "Reposition", Pad + 256f, yFooter, 100f, 48f, ButtonStyle.Secondary, s).Button;
            panel.footerHintText = Text(c, "FooterHint", "", 10f, MeterLensDesignTokens.TextSecondary, TextAlignmentOptions.Left, false, Pad + 364f, yFooter, 132f, 48f, wrap: true);
            var menu = Button(c, "Menu", "", W - Pad - 48f, yFooter, 48f, 48f, ButtonStyle.Disabled, s);
            panel.menuButton = menu.Button;
            for (int i = 0; i < 3; i++)
            {
                var bar = Rect(menu.Button.transform as RectTransform, "Bar" + i, 15.5f, 17f + i * 6f, 17f, 2f);
                var img = bar.gameObject.AddComponent<Image>();
                img.color = MeterLensDesignTokens.TextDisabled;
                img.raycastTarget = false;
            }

            return SavePrefab<InstrumentPlatePanel>(root, "InstrumentPlatePanel");
        }

        // ------------------------------------------------------------------ scene

        private static void BuildSceneObjects(SimulatedMeterFixture fixture, MeterMarkerRing marker, InstrumentPlatePanel panel,
            SpatialTether tether, PlacementToolbar toolbar)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<PointableCanvasModule>();

            var sys = new GameObject("MeterLens");
            var input = sys.AddComponent<MeterLensSelectInput>();
            var placer = sys.AddComponent<MeterOriginPlacer>();
            var moveMode = sys.AddComponent<PanelMoveModeController>();
            var controller = sys.AddComponent<MeterLensSceneController>();

            SetRef(placer, "input", input);
            SetRef(moveMode, "input", input);
            SetRef(controller, "input", input);
            SetRef(controller, "placer", placer);
            SetRef(controller, "moveMode", moveMode);
            SetRef(controller, "fixture", fixture);
            SetRef(controller, "markerPrefab", marker);
            SetRef(controller, "panelPrefab", panel);
            SetRef(controller, "tetherPrefab", tether);
            SetRef(controller, "toolbarPrefab", toolbar);
        }

        private static void SetRef(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null)
            {
                Debug.LogError($"[MeterLens] Field '{field}' not found on {target.GetType().Name}.");
                return;
            }
            prop.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void UpdateBuildSettings()
        {
            var scenes = EditorBuildSettings.scenes.Where(sc => sc.path != ScenePath && sc.path != BaselineScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(BaselineScenePath, true));
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ------------------------------------------------------------------ helpers

        private static GameObject MeshChild(Transform parent, string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        private static RectTransform WorldCanvas(Transform parent, string name, float wMm, float hMm, float localZ, out Canvas canvas)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.localPosition = new Vector3(0f, 0f, localZ);
            rt.localScale = Vector3.one * 0.001f;
            rt.sizeDelta = new Vector2(wMm, hMm);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
            return rt;
        }

        /// <summary>GraphicRaycaster + PointableCanvas + collider-backed RayInteractable so ISDK rays drive Unity UI.</summary>
        private static RayInteractable AddCanvasRayInput(GameObject canvasGo, float wMm, float hMm)
        {
            canvasGo.AddComponent<GraphicRaycaster>();
            var pointable = canvasGo.AddComponent<PointableCanvas>();
            pointable.InjectAllPointableCanvas(canvasGo.GetComponent<Canvas>());
            var collider = canvasGo.AddComponent<BoxCollider>();
            collider.isTrigger = true;
            collider.size = new Vector3(wMm, hMm, 2f); // canvas units (mm)
            return AddRayInteractable(canvasGo, collider, pointable, null, 0);
        }

        private static RayInteractable AddRayInteractable(GameObject host, Collider collider, IPointableElement pointable, IMovementProvider movement, int tiebreaker)
        {
            var surface = host.AddComponent<ColliderSurface>();
            surface.InjectAllColliderSurface(collider);
            var ri = host.AddComponent<RayInteractable>();
            ri.InjectAllRayInteractable(surface);
            if (pointable != null) ri.InjectOptionalPointableElement(pointable);
            if (movement != null) ri.InjectOptionalMovementProvider(movement);
            if (tiebreaker != 0)
            {
                var so = new SerializedObject(ri);
                so.FindProperty("_tiebreakerScore").intValue = tiebreaker;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            return ri;
        }

        private static RectTransform Rect(Transform parent, string name, float x, float yTop, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -yTop);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        private static RectTransform Stretch(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        private static Image Fill(RectTransform rt, Sprite sprite, Color color, float radiusMm)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = SpriteRadiusPx / radiusMm;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static RectTransform Card(Transform parent, string name, float x, float yTop, float w, float h, Sprites s)
        {
            var rt = Rect(parent, name, x, yTop, w, h);
            Fill(Stretch(rt, "Fill"), s.Fill, MeterLensDesignTokens.SurfaceCard, ButtonCorner);
            Fill(Stretch(rt, "Border"), s.Outline8, MeterLensDesignTokens.BorderStructural, ButtonCorner);
            return rt;
        }

        private static TextMeshProUGUI Text(Transform parent, string name, string text, float sizeMm, Color color,
            TextAlignmentOptions align, bool bold, float x, float yTop, float w, float h, bool wrap = false)
        {
            var rt = Rect(parent, name, x, yTop, w, h);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = TMP_Settings.defaultFontAsset;
            t.text = text;
            t.fontSize = sizeMm;
            t.color = color;
            t.alignment = align;
            t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.richText = true;
            t.raycastTarget = false;
            return t;
        }

        private enum ButtonStyle { Secondary, Primary, Disabled }

        private struct ButtonParts
        {
            public Button Button;
            public Image Border;
            public TextMeshProUGUI Label;
        }

        private static ButtonParts Button(Transform parent, string name, string label, float x, float yTop, float w, float h, ButtonStyle style, Sprites s)
        {
            var rt = Rect(parent, name, x, yTop, w, h);
            Color fill = style == ButtonStyle.Primary ? MeterLensDesignTokens.DataPower
                : style == ButtonStyle.Disabled ? MeterLensDesignTokens.SurfacePanel : MeterLensDesignTokens.SurfaceCard;
            var img = Fill(rt, s.Fill, fill, ButtonCorner);
            img.raycastTarget = true;

            Image border = null;
            if (style != ButtonStyle.Primary)
            {
                border = Fill(Stretch(rt, "Border"), s.Outline8,
                    style == ButtonStyle.Disabled ? MeterLensDesignTokens.BorderDisabled : MeterLensDesignTokens.BorderStructural, ButtonCorner);
            }

            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            cb.pressedColor = new Color(0.72f, 0.72f, 0.72f, 1f);
            cb.selectedColor = Color.white;
            cb.disabledColor = Color.white;
            cb.fadeDuration = 0.1f;
            btn.colors = cb;
            btn.interactable = style != ButtonStyle.Disabled;

            Color textColor = style == ButtonStyle.Primary ? MeterLensDesignTokens.SurfaceBase
                : style == ButtonStyle.Disabled ? MeterLensDesignTokens.TextDisabled : MeterLensDesignTokens.TextPrimary;
            var text = Text(rt, "Label", label, 16.7f, textColor, TextAlignmentOptions.Center, true, 0f, 0f, w, h);

            return new ButtonParts { Button = btn, Border = border, Label = text };
        }
    }
}
