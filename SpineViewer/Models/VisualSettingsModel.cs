using System.Windows.Media;

namespace SpineViewer.Models
{
    public class VisualSettingsModel
    {
        // Mesh 线条与节点是否使用屏幕绝对大小（不随缩放变小）
        public bool UseAbsoluteDebugSize { get; set; } = true;

        // Meshes 线条 (0-4)
        public Color MeshLineColor { get; set; } = Color.FromArgb(200, 255, 163, 0);
        public float MeshLineThickness { get; set; } = 1.5f;

        // Meshes 节点圆 (outline 0-4)
        public bool ShowMeshNodes { get; set; } = true;
        public float MeshNodeDiameter { get; set; } = 6.0f;
        public float MeshNodeOutlineThickness { get; set; } = 1.5f;
        public Color MeshNodeOutlineColor { get; set; } = Color.FromArgb(220, 255, 255, 255);
        public Color MeshNodeFillColor { get; set; } = Color.FromArgb(180, 0, 180, 255);

        // MeshHulls 轮廓（渲染在 Meshes 之上, 0-4）
        public Color MeshHullLineColor { get; set; } = Color.FromArgb(220, 0, 220, 255);
        public float MeshHullLineThickness { get; set; } = 2.0f;

        // 鼠标悬停插槽描边
        public Color HoverSlotOutlineColor { get; set; } = Color.FromArgb(230, 0, 255, 0);
        public float HoverSlotOutlineThickness { get; set; } = 2.0f;

        // 选中插槽填充与描边
        public Color SelectedSlotFillColor { get; set; } = Color.FromArgb(90, 0, 160, 255);
        public Color SelectedSlotOutlineColor { get; set; } = Color.FromArgb(240, 0, 160, 255);
        public float SelectedSlotOutlineThickness { get; set; } = 2.0f;

        // 选中图层的 Mesh 线条与节点圆 (0-4)
        public Color SelectedMeshLineColor { get; set; } = Color.FromArgb(230, 255, 80, 120);
        public float SelectedMeshLineThickness { get; set; } = 2.0f;
        public float SelectedMeshNodeDiameter { get; set; } = 7.0f;
        public float SelectedMeshNodeOutlineThickness { get; set; } = 1.5f;
        public Color SelectedMeshNodeOutlineColor { get; set; } = Color.FromArgb(240, 255, 255, 255);
        public Color SelectedMeshNodeFillColor { get; set; } = Color.FromArgb(220, 255, 60, 100);
    }
}
