using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

/// <summary>Drag handles for a CameraZone's box, plus buttons to measure the room and aim its camera.</summary>
[CustomEditor(typeof(CameraZone))]
public class CameraZoneEditor : Editor
{
    private readonly BoxBoundsHandle handle = new BoxBoundsHandle();

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var zone = (CameraZone)target;
        EditorGUILayout.Space();

        if (GUILayout.Button("Fit Box To Walls"))
        {
            Vector3 center = zone.transform.TransformPoint(zone.center);
            Quaternion frame = Quaternion.Euler(0f, zone.transform.eulerAngles.y, 0f);
            if (RoomTools.TryDetectRoom(center, frame, null, out var box, out string problem))
            {
                Undo.RecordObjects(new Object[] { zone, zone.transform }, "Fit Camera Zone");
                zone.transform.SetPositionAndRotation(box.center, box.rotation);
                zone.center = Vector3.zero;
                zone.size = box.size;
            }
            else
            {
                Debug.LogWarning($"{zone.name}: couldn't measure the room ({problem}).");
            }
        }

        using (new EditorGUI.DisabledScope(zone.zoneCamera == null))
        {
            if (GUILayout.Button("Re-aim Camera"))
            {
                Undo.RecordObject(zone.zoneCamera.transform, "Re-aim Camera");
                RoomTools.PlaceCamera(zone, zone.zoneCamera.transform.forward);
            }
            if (GUILayout.Button("Look Through Camera") && SceneView.lastActiveSceneView != null)
            {
                SceneView.lastActiveSceneView.AlignViewToObject(zone.zoneCamera.transform);
            }
        }
    }

    private void OnSceneGUI()
    {
        var zone = (CameraZone)target;
        using (new Handles.DrawingScope(new Color(0.2f, 0.8f, 1f), zone.transform.localToWorldMatrix))
        {
            handle.center = zone.center;
            handle.size = zone.size;
            EditorGUI.BeginChangeCheck();
            handle.DrawHandle();
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(zone, "Resize Camera Zone");
                zone.center = handle.center;
                zone.size = handle.size;
            }
        }
    }
}
