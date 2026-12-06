using QpcrPrimerStudio.Core;

namespace QpcrPrimerStudio.Desktop;

internal static class SearchResultSummary
{
    public static string Describe(TargetRun run)
    {
        var result = DescribeResult(run);
        if (run.RetryAdjustment is { Length: > 0 } change) result += "\n" + change;
        if (run.RegionSettings.PcrGoal is { SearchesByEndpoint: true } cloning && run.UsedParameters is { } endpoint)
            return result + (cloning.CloningLimits is { } limits
                ? $"\n克隆产物 {endpoint.MinProduct} bp · 本次限制：{CloningLimitEditor.Describe(limits)}"
                : $"\n仅按片段两端搜索 · 产物 {endpoint.MinProduct} bp · Tm、GC 和结构指标供查看");
        if (run.RegionSettings.PcrGoal?.AdvisoryLimits == true && run.UsedParameters is not null)
        {
            var flagged = run.Candidates.Count(c => c.LimitWarningSummary.Length > 0);
            return result + $"\n引物须位于标记两侧 · 超出设定 {flagged} 对（保留并标红）";
        }
        if (run.UsedParameters is { } p)
        {
            var gc = p.MinGc == 0 && p.MaxGc == 100 ? "不限" : $"{p.MinGc:g}–{p.MaxGc:g}%";
            var length = p.MinLength == PurposeDefaults.UnrestrictedMinLength && p.MaxLength == PurposeDefaults.UnrestrictedMaxLength
                ? $"引擎范围 {p.MinLength}–{p.MaxLength} nt" : $"{p.MinLength}–{p.MaxLength} nt";
            var difference = p.MaxTmDifference >= PurposeDefaults.UnrestrictedTmDifference ? "不限" : $"≤{p.MaxTmDifference:g} °C";
            var product = p.MinProduct == p.MaxProduct ? $"{p.MinProduct} bp" : $"{p.MinProduct}–{p.MaxProduct} bp";
            result += $"\n本次条件：Tm {p.MinTm:g}–{p.MaxTm:g} °C · GC {gc} · 引物 {length} · ΔTm {difference} · 产物 {product}";
        }
        return result;
    }

    private static string DescribeResult(TargetRun run)
    {
        var goal = run.RegionSettings.PcrGoal;
        var region = run.RegionEvidence.FirstOrDefault(line =>
            line.StartsWith("克隆片段 ") || line.StartsWith("鉴定标记 ")) ?? goal?.Label;
        var title = run.Target.Id + (region is null ? "" : $" · {region}") + $" · {run.State} · {run.Candidates.Count} 对";
        if (run.State == "失败")
        {
            var reason = run.Message.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
            return reason is null ? title : $"{title}\n{reason}";
        }
        if (run.State == "候选全部被质量规则排除" && run.RejectionCounts.Count > 0)
            return title + "\n" + string.Join("；", run.RejectionCounts.OrderByDescending(r => r.Value).Take(3).Select(r => $"{r.Key}（{r.Value} 对）"));
        if (run.State != "无候选") return title;
        var why = goal?.Purpose switch
        {
            PcrPurpose.Cloning when goal.SearchesByEndpoint && !goal.UsesCloningLimits => "未找到能在固定两端精确结合的引物对。",
            PcrPurpose.Cloning => "固定两端未找到满足当前条件的引物对。",
            PcrPurpose.Identification => "标记两侧未找到满足当前条件的引物对。",
            _ => "当前搜索条件下未找到引物对。"
        };
        var details = new List<string>();
        foreach (var stage in PrimerSearchCounts.Read(run.RawOutput))
        {
            var which = stage.Stage;
            var unit = which == "配对" ? "对" : "条";
            var reasons = stage.Reasons; var ok = stage.Passed;
            if (ok > 0) details.Add($"{which}：{ok} {unit}通过");
            else if (reasons.Count > 0)
                details.Add(which + "：" + string.Join("、", reasons.OrderByDescending(r => r.Value).Take(2).Select(r => $"{r.Value} {unit}{Label(r.Key)}")));
            else if (ok == 0 && which != "配对") details.Add($"{which}：0 条通过");
        }
        return title + "\n" + why + string.Join("；", details);
    }

    internal static string Label(string raw) => raw switch
    {
        "low tm" => "Tm 偏低", "high tm" => "Tm 偏高", "GC content failed" => "GC 含量超出范围",
        "high hairpin stability" => "发卡过稳", "long poly-x seq" => "连续相同碱基过多",
        "high any compl" => "自身互补过强", "high end compl" => "末端自身互补过强",
        "high any compl of pair" => "引物间互补过强", "high end compl of pair" => "引物间末端互补过强",
        "unacceptable product size" => "产物长度不符", "tm diff too large" => "引物 Tm 差过大",
        "overlap excluded region" => "与排除区域重叠", "too many Ns" => "含过多不确定碱基",
        "too short" => "长度不足", "too long" => "长度超限", _ => raw
    };
}
