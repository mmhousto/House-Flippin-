using System.Collections.Generic;
using System.Linq;
using System.Text;
using HouseFlippin.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// House Flippin > Update District Levels: brings the district levels already in the scene in line
/// with <see cref="BuildingCatalog.Stages"/> (names, goals, flips, time limits and order) without
/// rebuilding the town. A level the catalog has and the scene doesn't is made by copying the
/// district level after it (its spawn point and camera too); a level the catalog no longer has is
/// left where it is and reported.
/// </summary>
public static partial class SimplePolyNeighborhood
{
    [MenuItem("House Flippin/Update District Levels")]
    public static void UpdateDistrictLevels()
    {
        var gameManager = Object.FindAnyObjectByType<GameManager>();
        if (gameManager == null || gameManager.levels == null)
        {
            EditorUtility.DisplayDialog("House Flippin'", "Open GameScene first. It needs a GameManager with its levels.", "OK");
            return;
        }

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Update District Levels");
        var report = new StringBuilder();
        SyncDistrictStages(gameManager, report);
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(gameManager.gameObject.scene);
        report.AppendLine().AppendLine("Save the scene to keep it. Edit > Undo takes it back.");
        Debug.Log("District levels:\n" + report);
        EditorUtility.DisplayDialog("District levels", report.ToString(), "OK");
    }

    private static void SyncDistrictStages(GameManager gameManager, StringBuilder report)
    {
        var definitions = BuildingCatalog.Stages();
        var levels = gameManager.levels.Where(l => l != null).ToList();
        var inScene = levels.Where(l => IsDistrict(l.transform)).ToList();
        if (inScene.Count == 0)
        {
            report.AppendLine("• There are no district levels in the scene yet. Run House Flippin > Build Districts.");
            return;
        }

        // Which district each catalog level belongs to (the district of its buildings).
        string DistrictOf(int stage) => BuildingCatalog.Tiers.Where(t => t.Stage == stage).Select(t => t.District).FirstOrDefault();

        // Match by name first.
        var matched = new LevelStage[definitions.Length];
        var unclaimed = new List<LevelStage>(inScene);
        for (int i = 0; i < definitions.Length; i++)
        {
            var found = unclaimed.FirstOrDefault(s => s.displayName == definitions[i].Name);
            if (found == null) continue;
            matched[i] = found;
            unclaimed.Remove(found);
        }

        // Missing ones: a copy of the district's next level (or the one before, at the end of a district).
        int added = 0;
        for (int i = 0; i < definitions.Length; i++)
        {
            if (matched[i] != null) continue;
            string district = DistrictOf(i);
            LevelStage template = null;
            for (int j = i + 1; j < definitions.Length && template == null; j++)
                if (DistrictOf(j) == district) template = matched[j];
            for (int j = i - 1; j >= 0 && template == null; j--)
                if (DistrictOf(j) == district) template = matched[j];
            if (template == null)
            {
                report.AppendLine($"• Couldn't add \"{definitions[i].Name}\": {district} has no levels in the scene to copy. Run Build Districts.");
                continue;
            }
            var copy = Object.Instantiate(template.gameObject, template.transform.parent);
            Undo.RegisterCreatedObjectUndo(copy, "Add district level");
            copy.transform.SetSiblingIndex(template.transform.GetSiblingIndex());
            matched[i] = copy.GetComponent<LevelStage>();
            added++;
        }

        // Goals, flips and time limits from the catalog; names numbered within each district.
        var counts = new Dictionary<string, int>();
        foreach (var (stage, i) in matched.Select((s, i) => (s, i)))
        {
            if (stage == null) continue;
            Undo.RecordObject(stage, "Update district level");
            stage.CopyFrom(definitions[i]);
            EditorUtility.SetDirty(stage);
            string district = DistrictOf(i);
            counts[district] = counts.TryGetValue(district, out int n) ? n + 1 : 1;
            Undo.RecordObject(stage.gameObject, "Rename district level");
            stage.gameObject.name = $"{district} {counts[district]}: {definitions[i].Name}";
            if (stage.levelCamera != null && stage.levelCamera.transform.IsChildOf(stage.transform))
            {
                Undo.RecordObject(stage.levelCamera, "Rename camera");
                stage.levelCamera.name = $"CM {district} {counts[district]}";
            }
        }

        // The level list: everything else stays put; the district levels go, in catalog order, where they were.
        int insertAt = levels.FindIndex(l => IsDistrict(l.transform));
        var ordered = matched.Where(s => s != null).Concat(unclaimed).ToList();
        var rest = levels.Where(l => !IsDistrict(l.transform)).ToList();
        insertAt = Mathf.Clamp(levels.Take(insertAt).Count(l => !IsDistrict(l.transform)), 0, rest.Count);
        rest.InsertRange(insertAt, ordered);
        Undo.RecordObject(gameManager, "Update district levels");
        gameManager.levels = rest.ToArray();
        EditorUtility.SetDirty(gameManager);

        report.AppendLine($"• {ordered.Count - unclaimed.Count} district levels match the catalog, as levels {insertAt + 1}–{insertAt + ordered.Count - unclaimed.Count}.");
        if (added > 0)
            report.AppendLine($"• Added {added} level(s). Each starts at the spawn point of the level it was copied from; Build Districts gives it its own.");
        foreach (var stage in unclaimed)
            report.AppendLine($"• \"{stage.displayName}\" isn't in the catalog any more. It was left in the level list after the others; delete it if it's not wanted.");
        report.AppendLine("• Best times and checkpoints saved for levels after the new ones now belong to the level before; clear the save if that matters.");
    }
}
