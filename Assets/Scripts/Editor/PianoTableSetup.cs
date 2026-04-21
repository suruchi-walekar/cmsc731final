using UnityEditor;
using UnityEngine;

public static class PianoTableSetup
{
    private const float Padding       = 0.03f; // overhang beyond the keys on each side
    private const float TopThickness  = 0.02f;
    private const float LegSize       = 0.03f;
    private const float LegHeight     = 0.25f;
    private const float KeyPressDepth = 0.01f; // must be >= PianoKey.pressDepth

    [MenuItem("Piano/Create Table")]
    private static void CreateTable()
    {
        if (GameObject.Find("PianoTable") != null)
        {
            EditorUtility.DisplayDialog("Piano Table", "A PianoTable already exists in the scene.", "OK");
            return;
        }

        var piano = GameObject.Find("PianoOctave");
        float centerX, centerZ, pianoBottomY, tableWidth, tableDepth;
        if (piano != null)
        {
            var renderers = piano.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                var bounds = renderers[0].bounds;
                foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                centerX      = bounds.center.x;
                centerZ      = bounds.center.z;
                pianoBottomY = bounds.min.y;
                tableWidth   = bounds.size.x + Padding * 2f;
                tableDepth   = bounds.size.z + Padding * 2f;
            }
            else
            {
                centerX = piano.transform.position.x;
                centerZ = piano.transform.position.z;
                pianoBottomY = piano.transform.position.y - 0.008f;
                tableWidth   = 0.38f;
                tableDepth   = 0.18f;
            }
        }
        else
        {
            centerX = 0f; centerZ = 0f; pianoBottomY = 1.49f;
            tableWidth = 0.38f; tableDepth = 0.18f;
        }

        float tabletopCenterY = pianoBottomY - TopThickness * 0.5f - KeyPressDepth;

        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetColor("_BaseColor", new Color(0.4f, 0.2f, 0.1f));
        AssetDatabase.CreateAsset(mat, "Assets/Materials/PianoTableMaterial.mat");

        var root = new GameObject("PianoTable");
        root.transform.position = new Vector3(centerX, tabletopCenterY, centerZ);
        Undo.RegisterCreatedObjectUndo(root, "Create Piano Table");

        CreatePart("Tabletop", root.transform,
            Vector3.zero,
            new Vector3(tableWidth, TopThickness, tableDepth), mat);

        float xOff = (tableWidth  - LegSize) * 0.5f;
        float zOff = (tableDepth - LegSize) * 0.5f;
        float legY  = -TopThickness * 0.5f - LegHeight * 0.5f;

        CreatePart("Leg_FL", root.transform, new Vector3(-xOff, legY,  zOff), new Vector3(LegSize, LegHeight, LegSize), mat);
        CreatePart("Leg_FR", root.transform, new Vector3( xOff, legY,  zOff), new Vector3(LegSize, LegHeight, LegSize), mat);
        CreatePart("Leg_BL", root.transform, new Vector3(-xOff, legY, -zOff), new Vector3(LegSize, LegHeight, LegSize), mat);
        CreatePart("Leg_BR", root.transform, new Vector3( xOff, legY, -zOff), new Vector3(LegSize, LegHeight, LegSize), mat);

        Selection.activeGameObject = root;
    }

    private static void CreatePart(string partName, Transform parent, Vector3 localPos, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = partName;
        go.transform.SetParent(parent);
        go.transform.localPosition = localPos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().material = mat;
        Object.DestroyImmediate(go.GetComponent<BoxCollider>());
    }
}
