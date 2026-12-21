using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Dalamud.Game;
using Dalamud.Plugin.Services;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using GameAction = Lumina.Excel.Sheets.Action;

namespace AbilitySounds.Game;

internal enum JobGroup { Tank, Healer, Melee, PhysicalRanged, MagicalRanged, Limited }

internal sealed record Job(uint Id, uint ParentId, string Name, string Abbreviation, string EnglishAbbreviation, JobGroup Group)
{
    public uint IconId => 62100 + Id;
}

internal sealed record Ability(uint Id, string Name, uint IconId, int Level);

internal sealed class JobCatalog
{
    private readonly IDataManager data;
    private readonly Dictionary<uint, List<Ability>> abilityCache = new();

    public IReadOnlyList<Job> Jobs { get; }

    public JobCatalog(IDataManager data)
    {
        this.data = data;
        var english = data.GetExcelSheet<ClassJob>(ClientLanguage.English);
        var textInfo = CultureInfo.CurrentCulture.TextInfo;
        var jobs = new List<Job>();

        foreach (var row in data.GetExcelSheet<ClassJob>())
        {
            var name = row.Name.ExtractText();

            if (row.RowId == 0 || row.JobIndex == 0 || row.Role == 0 || name.Length == 0)
                continue;

            var group = row.IsLimitedJob ? JobGroup.Limited : row.Role switch
            {
                1 => JobGroup.Tank,
                4 => JobGroup.Healer,
                2 => JobGroup.Melee,
                _ => row.PrimaryStat == 2 ? JobGroup.PhysicalRanged : JobGroup.MagicalRanged, // 2 = Dexterity
            };

            jobs.Add(new Job(
                row.RowId,
                row.ClassJobParent.RowId,
                textInfo.ToTitleCase(name),
                row.Abbreviation.ExtractText(),
                english.GetRow(row.RowId).Abbreviation.ExtractText(),
                group));
        }

        Jobs = jobs.OrderBy(j => j.Group).ThenBy(j => j.Id).ToList();
    }

    public Job? Find(uint jobId) => Jobs.FirstOrDefault(j => j.Id == jobId);

    public GameAction? FindAction(uint actionId) => data.GetExcelSheet<GameAction>().GetRowOrDefault(actionId);

    public IReadOnlyList<Ability> AbilitiesFor(Job job)
    {
        if (abilityCache.TryGetValue(job.Id, out var cached))
            return cached;

        var categories = data.GetExcelSheet<ClassJobCategory>();
        var rawCategories = data.GetExcelSheet<RawRow>(null, "ClassJobCategory");
        var sheet = data.GetExcelSheet<GameAction>();
        var limitBreaks = new HashSet<uint>();

        if (data.GetExcelSheet<ClassJob>().GetRowOrDefault(job.Id) is { } classJob)
        {
            limitBreaks.Add(classJob.LimitBreak1.RowId);
            limitBreaks.Add(classJob.LimitBreak2.RowId);
            limitBreaks.Add(classJob.LimitBreak3.RowId);
            limitBreaks.Remove(0);
        }

        bool Includes(uint categoryId, uint classJobId, string abbreviation)
        {
            if (categories.GetRowOrDefault(categoryId) is not { } category)
                return false;

            var property = typeof(ClassJobCategory).GetProperty(abbreviation);
            if (property != null)
                return (bool)property.GetValue(category)!;

            var raw = rawCategories.GetRowOrDefault(categoryId);
            var column = (int)classJobId + 1;
            return raw is { } r && column < rawCategories.Columns.Count && r.ReadBoolColumn(column);
        }

        var parentAbbreviation = job.ParentId != job.Id && job.ParentId != 0
            ? data.GetExcelSheet<ClassJob>(ClientLanguage.English).GetRow(job.ParentId).Abbreviation.ExtractText()
            : null;

        bool Belongs(GameAction action)
        {
            if (limitBreaks.Contains(action.RowId))
                return true;

            if (action.IsPvP || action.ActionCategory.RowId is not (2 or 3 or 4))
                return false;

            var owner = action.ClassJob.RowId;
            if (owner == job.Id || (parentAbbreviation != null && owner == job.ParentId))
                return true;

            // Follow-ups, combo/proc replacements and pet actions are not "player actions", but they
            // carry a job-specific category. Category 1 (all classes) is excluded to skip duty actions.
            if (action.ClassJobLevel == 0 || (!action.IsPlayerAction && action.ClassJobCategory.RowId == 1))
                return false;

            return Includes(action.ClassJobCategory.RowId, job.Id, job.EnglishAbbreviation)
                   || (parentAbbreviation != null &&
                       Includes(action.ClassJobCategory.RowId, job.ParentId, parentAbbreviation));
        }

        var result = sheet
            .Where(a => a.RowId != 0 && a.Icon != 0 && a.Icon != 405 && Belongs(a))
            .Select(a => new Ability(a.RowId, a.Name.ExtractText(), a.Icon, a.ClassJobLevel))
            .Where(a => a.Name.Length > 0)
            .OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(a => a.Id)
            .ToList();

        abilityCache[job.Id] = result;
        return result;
    }
}
