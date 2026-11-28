using System.Collections.Generic;

namespace BlockClimber.Core
{
    /// <summary>ステージ配置が遊べるかの検証。問題があればその内容を返し、なければ空。</summary>
    public static class LevelValidator
    {
        /// <summary>V-01：葉のIDが重複せず、種類が設定にあり、葉どうし・葉と茂みが重なっていない。</summary>
        public static List<string> CheckIntegrity(LevelData level, GameConfig config)
        {
            var errors = new List<string>();
            if (level.Leaves == null || level.Leaves.Count == 0)
            {
                errors.Add("葉が1枚もない");
                return errors;
            }

            var ids = new HashSet<string>();
            foreach (var leaf in level.Leaves)
            {
                if (string.IsNullOrEmpty(leaf.Id)) errors.Add("IDのない葉がある");
                else if (!ids.Add(leaf.Id)) errors.Add($"葉のIDが重複: {leaf.Id}");
                if (leaf.Segments <= 0) errors.Add($"{leaf.Id}: 区画数が0以下");
                if (leaf.Type == null || !config.Leaf.Durations.ContainsKey(leaf.Type)) errors.Add($"{leaf.Id}: 設定にない種類 '{leaf.Type}'");
                var rect = LevelGeometry.LeafRect(leaf, config);
                if (rect.Left < 0f || rect.Right > config.StageWidth) errors.Add($"{leaf.Id}: ステージの横幅からはみ出している");
            }

            for (var i = 0; i < level.Leaves.Count; i++)
            {
                var a = LevelGeometry.LeafRect(level.Leaves[i], config);
                for (var j = i + 1; j < level.Leaves.Count; j++)
                {
                    if (a.Overlaps(LevelGeometry.LeafRect(level.Leaves[j], config)))
                    {
                        errors.Add($"葉が重なっている: {level.Leaves[i].Id} と {level.Leaves[j].Id}");
                    }
                }
                foreach (var thicket in level.Thickets)
                {
                    if (a.Overlaps(LevelGeometry.ThicketRect(thicket, config)))
                    {
                        errors.Add($"葉が茂みと重なっている: {level.Leaves[i].Id}（茂み y={thicket.Y}）");
                    }
                }
            }

            if (level.StartLeafId != null && !ids.Contains(level.StartLeafId))
            {
                errors.Add($"開始の葉 {level.StartLeafId} がない");
            }
            return errors;
        }

        /// <summary>
        /// V-02：どの足場（葉の上面・茂みの上面）からも、次に高い足場が1段目＋2段目で届く高さにある。
        /// 届く高さ＝1段目の高さ＋2段目の高さ−余裕（ジャックの中心が上がる高さ＝下端が上がる高さ）。
        /// </summary>
        public static List<string> CheckReachability(LevelData level, GameConfig config)
        {
            var errors = new List<string>();
            var reach = LevelGeometry.FirstJumpHeight(config) + LevelGeometry.SecondJumpHeight(config) - config.Validation.ReachMargin;

            var platforms = new List<(float Top, string Name)>();
            foreach (var leaf in level.Leaves) platforms.Add((leaf.Y, leaf.Id));
            foreach (var thicket in level.Thickets)
            {
                platforms.Add((LevelGeometry.ThicketRect(thicket, config).Top, $"茂み(y={thicket.Y})"));
            }
            platforms.Sort((a, b) => a.Top.CompareTo(b.Top));

            for (var i = 0; i < platforms.Count; i++)
            {
                // 同じ高さの足場は飛ばして、次に高い足場を探す
                var next = i + 1;
                while (next < platforms.Count && platforms[next].Top <= platforms[i].Top) next++;
                if (next >= platforms.Count) break;
                var gap = platforms[next].Top - platforms[i].Top;
                if (gap > reach)
                {
                    errors.Add($"{platforms[i].Name} から {platforms[next].Name} まで {gap:F2} 高く、届く高さ {reach:F2} を超える");
                }
            }
            return errors;
        }

        /// <summary>V-03：茂みの真下に足場の葉があり、そこからの1段目で茂みの下面に届く。</summary>
        public static List<string> CheckThickets(LevelData level, GameConfig config)
        {
            var errors = new List<string>();
            var leaves = new Dictionary<string, LeafData>();
            foreach (var leaf in level.Leaves)
            {
                if (leaf.Id != null) leaves[leaf.Id] = leaf;
            }

            // 1段目で頭（ジャックの上端）が届く高さ＝足場の上面＋直径＋1段目の高さ
            var headReach = 2f * config.Jack.Radius + LevelGeometry.FirstJumpHeight(config) - config.Validation.ReachMargin;
            foreach (var thicket in level.Thickets)
            {
                if (thicket.Rows <= 0) errors.Add($"茂み(y={thicket.Y}): 段数が0以下");
                if (thicket.FloorLeafIds == null || thicket.FloorLeafIds.Count == 0)
                {
                    errors.Add($"茂み(y={thicket.Y}): 足場の葉が指定されていない");
                    continue;
                }
                foreach (var id in thicket.FloorLeafIds)
                {
                    if (!leaves.TryGetValue(id, out var floor))
                    {
                        errors.Add($"茂み(y={thicket.Y}): 足場の葉 {id} がない");
                        continue;
                    }
                    if (floor.Y >= thicket.Y)
                    {
                        errors.Add($"茂み(y={thicket.Y}): 足場の葉 {id} が茂みの下にない");
                        continue;
                    }
                    var gap = thicket.Y - floor.Y;
                    if (gap > headReach)
                    {
                        errors.Add($"茂み(y={thicket.Y}): 足場の葉 {id} から {gap:F2} 上で、1段目で届く {headReach:F2} を超える");
                    }
                    // 足場と茂みの間に別の葉が挟まっていない（真下である）
                    var floorRect = LevelGeometry.LeafRect(floor, config);
                    foreach (var other in level.Leaves)
                    {
                        if (other == floor || other.Y <= floor.Y || other.Y >= thicket.Y) continue;
                        var otherRect = LevelGeometry.LeafRect(other, config);
                        if (otherRect.Left < floorRect.Right && floorRect.Left < otherRect.Right)
                        {
                            errors.Add($"茂み(y={thicket.Y}): 足場の葉 {id} との間に {other.Id} が挟まっている");
                        }
                    }
                }
            }
            return errors;
        }
    }
}
