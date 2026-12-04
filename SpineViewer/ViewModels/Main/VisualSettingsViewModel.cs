using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Spine;
using SpineViewer.Models;
using SpineViewer.Utils;
using System.IO;
using System.Windows.Media;

namespace SpineViewer.ViewModels.Main
{
    public class VisualSettingsViewModel : ObservableObject
    {
        public static readonly string VisualSettingsFilePath = Path.Combine(App.DataDirectory, "visualsettings.json");

        private VisualSettingsModel _model = new();
        private bool _suppressSave;

        public VisualSettingsViewModel()
        {
            Load();
        }

        private static SFML.Graphics.Color ToSfml(Color c) => new(c.R, c.G, c.B, c.A);

        public void ApplyToRenderer()
        {
            SpineObject.MeshLineColor = ToSfml(_model.MeshLineColor);
            SpineObject.MeshLineThickness = _model.MeshLineThickness;
            SpineObject.ShowMeshNodes = _model.ShowMeshNodes;
            SpineObject.MeshNodeDiameter = _model.MeshNodeDiameter;
            SpineObject.MeshNodeOutlineThickness = _model.MeshNodeOutlineThickness;
            SpineObject.MeshNodeOutlineColor = ToSfml(_model.MeshNodeOutlineColor);
            SpineObject.MeshNodeFillColor = ToSfml(_model.MeshNodeFillColor);

            SpineObject.MeshHullLineColor = ToSfml(_model.MeshHullLineColor);
            SpineObject.MeshHullLineThickness = _model.MeshHullLineThickness;

            SpineObject.HoverSlotOutlineColor = ToSfml(_model.HoverSlotOutlineColor);
            SpineObject.HoverSlotOutlineThickness = _model.HoverSlotOutlineThickness;

            SpineObject.SelectedSlotFillColor = ToSfml(_model.SelectedSlotFillColor);
            SpineObject.SelectedSlotOutlineColor = ToSfml(_model.SelectedSlotOutlineColor);
            SpineObject.SelectedSlotOutlineThickness = _model.SelectedSlotOutlineThickness;

            SpineObject.SelectedMeshLineColor = ToSfml(_model.SelectedMeshLineColor);
            SpineObject.SelectedMeshLineThickness = _model.SelectedMeshLineThickness;
            SpineObject.SelectedMeshNodeDiameter = _model.SelectedMeshNodeDiameter;
            SpineObject.SelectedMeshNodeOutlineThickness = _model.SelectedMeshNodeOutlineThickness;
            SpineObject.SelectedMeshNodeOutlineColor = ToSfml(_model.SelectedMeshNodeOutlineColor);
            SpineObject.SelectedMeshNodeFillColor = ToSfml(_model.SelectedMeshNodeFillColor);
        }

        public void Load()
        {
            if (JsonHelper.Deserialize<VisualSettingsModel>(VisualSettingsFilePath, out var loaded, true) && loaded is not null)
            {
                _model = loaded;
            }
            ApplyToRenderer();
            NotifyAll();
        }

        public void Save()
        {
            JsonHelper.Serialize(_model, VisualSettingsFilePath);
        }

        /// <summary>
        /// 在配色器拖动时实时预览颜色，不写入磁盘保存
        /// </summary>
        public void SetPreviewColor(string propertyName, Color color)
        {
            _suppressSave = true;
            try
            {
                var prop = typeof(VisualSettingsViewModel).GetProperty(propertyName);
                prop?.SetValue(this, color);
            }
            finally
            {
                _suppressSave = false;
            }
        }

        private void NotifyAll() => OnPropertyChanged(string.Empty);

        private void ApplyAndSave()
        {
            ApplyToRenderer();
            if (!_suppressSave) Save();
        }

        public bool UseAbsoluteDebugSize
        {
            get => _model.UseAbsoluteDebugSize;
            set { if (_model.UseAbsoluteDebugSize == value) return; _model.UseAbsoluteDebugSize = value; OnPropertyChanged(); Save(); }
        }

        // --- Meshes 线条 (0-4) ---
        public Color MeshLineColor
        {
            get => _model.MeshLineColor;
            set { if (_model.MeshLineColor == value) return; _model.MeshLineColor = value; OnPropertyChanged(); OnPropertyChanged(nameof(MeshLineAlpha)); ApplyAndSave(); }
        }
        public byte MeshLineAlpha
        {
            get => _model.MeshLineColor.A;
            set => MeshLineColor = Color.FromArgb(value, _model.MeshLineColor.R, _model.MeshLineColor.G, _model.MeshLineColor.B);
        }
        public float MeshLineThickness
        {
            get => _model.MeshLineThickness;
            set { value = Math.Clamp(value, 0f, 8f); if (Math.Abs(_model.MeshLineThickness - value) < 1e-4f) return; _model.MeshLineThickness = value; OnPropertyChanged(); ApplyAndSave(); }
        }

        // --- Meshes 节点圆 (outline 0-4) ---
        public bool ShowMeshNodes
        {
            get => _model.ShowMeshNodes;
            set { if (_model.ShowMeshNodes == value) return; _model.ShowMeshNodes = value; OnPropertyChanged(); ApplyAndSave(); }
        }
        public float MeshNodeDiameter
        {
            get => _model.MeshNodeDiameter;
            set { value = Math.Clamp(value, 0f, 10f); if (Math.Abs(_model.MeshNodeDiameter - value) < 1e-4f) return; _model.MeshNodeDiameter = value; OnPropertyChanged(); ApplyAndSave(); }
        }
        public float MeshNodeOutlineThickness
        {
            get => _model.MeshNodeOutlineThickness;
            set { value = Math.Clamp(value, 0f, 8f); if (Math.Abs(_model.MeshNodeOutlineThickness - value) < 1e-4f) return; _model.MeshNodeOutlineThickness = value; OnPropertyChanged(); ApplyAndSave(); }
        }
        public Color MeshNodeOutlineColor
        {
            get => _model.MeshNodeOutlineColor;
            set { if (_model.MeshNodeOutlineColor == value) return; _model.MeshNodeOutlineColor = value; OnPropertyChanged(); OnPropertyChanged(nameof(MeshNodeOutlineAlpha)); ApplyAndSave(); }
        }
        public byte MeshNodeOutlineAlpha
        {
            get => _model.MeshNodeOutlineColor.A;
            set => MeshNodeOutlineColor = Color.FromArgb(value, _model.MeshNodeOutlineColor.R, _model.MeshNodeOutlineColor.G, _model.MeshNodeOutlineColor.B);
        }
        public Color MeshNodeFillColor
        {
            get => _model.MeshNodeFillColor;
            set { if (_model.MeshNodeFillColor == value) return; _model.MeshNodeFillColor = value; OnPropertyChanged(); OnPropertyChanged(nameof(MeshNodeFillAlpha)); ApplyAndSave(); }
        }
        public byte MeshNodeFillAlpha
        {
            get => _model.MeshNodeFillColor.A;
            set => MeshNodeFillColor = Color.FromArgb(value, _model.MeshNodeFillColor.R, _model.MeshNodeFillColor.G, _model.MeshNodeFillColor.B);
        }

        // --- MeshHulls 轮廓 (0-4) ---
        public Color MeshHullLineColor
        {
            get => _model.MeshHullLineColor;
            set { if (_model.MeshHullLineColor == value) return; _model.MeshHullLineColor = value; OnPropertyChanged(); OnPropertyChanged(nameof(MeshHullLineAlpha)); ApplyAndSave(); }
        }
        public byte MeshHullLineAlpha
        {
            get => _model.MeshHullLineColor.A;
            set => MeshHullLineColor = Color.FromArgb(value, _model.MeshHullLineColor.R, _model.MeshHullLineColor.G, _model.MeshHullLineColor.B);
        }
        public float MeshHullLineThickness
        {
            get => _model.MeshHullLineThickness;
            set { value = Math.Clamp(value, 0f, 8f); if (Math.Abs(_model.MeshHullLineThickness - value) < 1e-4f) return; _model.MeshHullLineThickness = value; OnPropertyChanged(); ApplyAndSave(); }
        }

        // --- 鼠标悬停插槽描边 ---
        public Color HoverSlotOutlineColor
        {
            get => _model.HoverSlotOutlineColor;
            set { if (_model.HoverSlotOutlineColor == value) return; _model.HoverSlotOutlineColor = value; OnPropertyChanged(); OnPropertyChanged(nameof(HoverSlotOutlineAlpha)); ApplyAndSave(); }
        }
        public byte HoverSlotOutlineAlpha
        {
            get => _model.HoverSlotOutlineColor.A;
            set => HoverSlotOutlineColor = Color.FromArgb(value, _model.HoverSlotOutlineColor.R, _model.HoverSlotOutlineColor.G, _model.HoverSlotOutlineColor.B);
        }
        public float HoverSlotOutlineThickness
        {
            get => _model.HoverSlotOutlineThickness;
            set { value = Math.Clamp(value, 0f, 8f); if (Math.Abs(_model.HoverSlotOutlineThickness - value) < 1e-4f) return; _model.HoverSlotOutlineThickness = value; OnPropertyChanged(); ApplyAndSave(); }
        }

        // --- 选中插槽填充与描边 ---
        public Color SelectedSlotFillColor
        {
            get => _model.SelectedSlotFillColor;
            set { if (_model.SelectedSlotFillColor == value) return; _model.SelectedSlotFillColor = value; OnPropertyChanged(); OnPropertyChanged(nameof(SelectedSlotFillAlpha)); ApplyAndSave(); }
        }
        public byte SelectedSlotFillAlpha
        {
            get => _model.SelectedSlotFillColor.A;
            set => SelectedSlotFillColor = Color.FromArgb(value, _model.SelectedSlotFillColor.R, _model.SelectedSlotFillColor.G, _model.SelectedSlotFillColor.B);
        }
        public Color SelectedSlotOutlineColor
        {
            get => _model.SelectedSlotOutlineColor;
            set { if (_model.SelectedSlotOutlineColor == value) return; _model.SelectedSlotOutlineColor = value; OnPropertyChanged(); OnPropertyChanged(nameof(SelectedSlotOutlineAlpha)); ApplyAndSave(); }
        }
        public byte SelectedSlotOutlineAlpha
        {
            get => _model.SelectedSlotOutlineColor.A;
            set => SelectedSlotOutlineColor = Color.FromArgb(value, _model.SelectedSlotOutlineColor.R, _model.SelectedSlotOutlineColor.G, _model.SelectedSlotOutlineColor.B);
        }
        public float SelectedSlotOutlineThickness
        {
            get => _model.SelectedSlotOutlineThickness;
            set { value = Math.Clamp(value, 0f, 8f); if (Math.Abs(_model.SelectedSlotOutlineThickness - value) < 1e-4f) return; _model.SelectedSlotOutlineThickness = value; OnPropertyChanged(); ApplyAndSave(); }
        }

        // --- 选中图层的 Mesh 线条与节点圆 (0-4) ---
        public Color SelectedMeshLineColor
        {
            get => _model.SelectedMeshLineColor;
            set { if (_model.SelectedMeshLineColor == value) return; _model.SelectedMeshLineColor = value; OnPropertyChanged(); OnPropertyChanged(nameof(SelectedMeshLineAlpha)); ApplyAndSave(); }
        }
        public byte SelectedMeshLineAlpha
        {
            get => _model.SelectedMeshLineColor.A;
            set => SelectedMeshLineColor = Color.FromArgb(value, _model.SelectedMeshLineColor.R, _model.SelectedMeshLineColor.G, _model.SelectedMeshLineColor.B);
        }
        public float SelectedMeshLineThickness
        {
            get => _model.SelectedMeshLineThickness;
            set { value = Math.Clamp(value, 0f, 8f); if (Math.Abs(_model.SelectedMeshLineThickness - value) < 1e-4f) return; _model.SelectedMeshLineThickness = value; OnPropertyChanged(); ApplyAndSave(); }
        }
        public float SelectedMeshNodeDiameter
        {
            get => _model.SelectedMeshNodeDiameter;
            set { value = Math.Clamp(value, 0f, 10f); if (Math.Abs(_model.SelectedMeshNodeDiameter - value) < 1e-4f) return; _model.SelectedMeshNodeDiameter = value; OnPropertyChanged(); ApplyAndSave(); }
        }
        public float SelectedMeshNodeOutlineThickness
        {
            get => _model.SelectedMeshNodeOutlineThickness;
            set { value = Math.Clamp(value, 0f, 8f); if (Math.Abs(_model.SelectedMeshNodeOutlineThickness - value) < 1e-4f) return; _model.SelectedMeshNodeOutlineThickness = value; OnPropertyChanged(); ApplyAndSave(); }
        }
        public Color SelectedMeshNodeOutlineColor
        {
            get => _model.SelectedMeshNodeOutlineColor;
            set { if (_model.SelectedMeshNodeOutlineColor == value) return; _model.SelectedMeshNodeOutlineColor = value; OnPropertyChanged(); OnPropertyChanged(nameof(SelectedMeshNodeOutlineAlpha)); ApplyAndSave(); }
        }
        public byte SelectedMeshNodeOutlineAlpha
        {
            get => _model.SelectedMeshNodeOutlineColor.A;
            set => SelectedMeshNodeOutlineColor = Color.FromArgb(value, _model.SelectedMeshNodeOutlineColor.R, _model.SelectedMeshNodeOutlineColor.G, _model.SelectedMeshNodeOutlineColor.B);
        }
        public Color SelectedMeshNodeFillColor
        {
            get => _model.SelectedMeshNodeFillColor;
            set { if (_model.SelectedMeshNodeFillColor == value) return; _model.SelectedMeshNodeFillColor = value; OnPropertyChanged(); OnPropertyChanged(nameof(SelectedMeshNodeFillAlpha)); ApplyAndSave(); }
        }
        public byte SelectedMeshNodeFillAlpha
        {
            get => _model.SelectedMeshNodeFillColor.A;
            set => SelectedMeshNodeFillColor = Color.FromArgb(value, _model.SelectedMeshNodeFillColor.R, _model.SelectedMeshNodeFillColor.G, _model.SelectedMeshNodeFillColor.B);
        }

        public RelayCommand Cmd_ResetDefaults => _cmd_ResetDefaults ??= new(() =>
        {
            _model = new VisualSettingsModel();
            ApplyAndSave();
            NotifyAll();
        });
        private RelayCommand? _cmd_ResetDefaults;
    }
}
