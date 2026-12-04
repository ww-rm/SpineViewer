using SpineViewer.Utils;
using System.Collections.Generic;
using System.IO;

namespace SpineViewer.Models
{
    /// <summary>
    /// 插槽自定义别名与分组信息（独立保存为 .slotmeta.json，不修改原始 skel/atlas 文件）
    /// </summary>
    public class SlotLayoutModel
    {
        public Dictionary<string, string> Aliases { get; set; } = [];
        public List<SlotGroupModel> Groups { get; set; } = [];

        public static string GetSidecarPath(string skelPath) => $"{skelPath}.slotmeta.json";

        public static SlotLayoutModel LoadForSkel(string? skelPath)
        {
            if (string.IsNullOrWhiteSpace(skelPath))
                return new SlotLayoutModel();

            var metaPath = GetSidecarPath(skelPath);
            if (File.Exists(metaPath) && JsonHelper.Deserialize<SlotLayoutModel>(metaPath, out var model, true) && model is not null)
            {
                model.Aliases ??= [];
                model.Groups ??= [];
                return model;
            }
            return new SlotLayoutModel();
        }

        public void SaveForSkel(string? skelPath)
        {
            if (string.IsNullOrWhiteSpace(skelPath)) return;
            JsonHelper.Serialize(this, GetSidecarPath(skelPath));
        }
    }

    public class SlotGroupModel
    {
        public string Name { get; set; } = "Group";
        public bool IsExpanded { get; set; } = true;
        public List<string> Slots { get; set; } = [];
    }
}
