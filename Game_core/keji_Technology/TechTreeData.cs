// keji_shu 科技树数据（与网页编辑器 tech_tree.json 格式一致）
using System.Collections.Generic;
using System.Text.Json;

namespace TrueLanguage.Map.Tech
{
    /// <summary>
    /// 科技节点（与 tool/tech_tree_editor.html 的 JSON 格式对应）
    /// 注意：无研究成本、无层级——玩家不能自选科技，研发速度由 AI/国力决定。
    /// </summary>
    public class TechNode
    {
        public int Id;
        public string Name;
        public string Desc;
        public float X;
        public float Y;
    }

    /// <summary>
    /// 前置关系（与编辑器 JSON 对应：tech 需要 requires 解锁）
    /// </summary>
    public class TechPrereq
    {
        public int Tech;
        public int Requires;
    }

    /// <summary>
    /// 科技树根数据
    /// </summary>
    public class TechTreeData
    {
        public List<TechNode> Techs = new List<TechNode>();
        public List<TechPrereq> Prereqs = new List<TechPrereq>();

        /// <summary>
        /// 从 JSON 字符串加载
        /// </summary>
        public static TechTreeData FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new TechTreeData();
            try
            {
                var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                var data = JsonSerializer.Deserialize<TechTreeData>(json, options);
                return data ?? new TechTreeData();
            }
            catch
            {
                return new TechTreeData();
            }
        }

        /// <summary>
        /// 获取某科技的前置科技名列表
        /// </summary>
        public List<string> GetPrereqNames(int techId)
        {
            var names = new List<string>();
            foreach (var p in Prereqs)
            {
                if (p.Tech == techId)
                {
                    var node = Techs.Find(t => t.Id == p.Requires);
                    if (node != null) names.Add(node.Name);
                }
            }
            return names;
        }

        /// <summary>
        /// 获取某科技的前置是否全部满足（按已解锁集合判断）
        /// </summary>
        public bool PrereqsMet(int techId, HashSet<int> unlocked)
        {
            foreach (var p in Prereqs)
            {
                if (p.Tech == techId && !unlocked.Contains(p.Requires))
                    return false;
            }
            return true;
        }
    }
}
