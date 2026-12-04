using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Spine;
using Spine.Interfaces;
using SpineViewer.Models;
using System.Collections;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;

namespace SpineViewer.ViewModels.Main
{
    public class SpineObjectTabViewModel : ObservableObject
    {
        private SpineObjectModel[] _selectedObjects = [];
        private readonly ObservableCollection<SkinViewModel> _skins = [];
        private readonly ObservableCollection<SlotViewModel> _slots = [];
        private readonly ObservableCollection<object> _slotTreeNodes = [];
        private readonly ObservableCollection<AnimationTrackViewModel> _animationTracks = [];
        private readonly ObservableCollection<AnimationListItemViewModel> _animationItems = [];
        private string? _lastSingleAnimation;
        private SlotLayoutModel _slotLayout = new();

        public SpineObjectModel[] SelectedObjects
        {
            get => _selectedObjects;
            set
            {
                if (ReferenceEquals(_selectedObjects, value)) return;

                // 清空之前的所有内容
                foreach (var obj in _selectedObjects) 
                    obj.PropertyChanged -= SingleModel_PropertyChanged;

                foreach (var obj in _selectedObjects)
                {
                    obj.HoveredSlotName = null;
                    obj.SelectedSlotNames = [];
                }

                _skins.Clear();
                _slots.Clear();
                _slotTreeNodes.Clear();
                _animationTracks.Clear();
                _animationItems.Clear();
                _lastSingleAnimation = null;
                _slotLayout = new();

                // 生成新的内容
                _selectedObjects = value ?? [];
                if (_selectedObjects.Length > 0)
                {
                    foreach (var obj in _selectedObjects)
                        obj.PropertyChanged += SingleModel_PropertyChanged;

                    IEnumerable<string> commonSkinNames = _selectedObjects[0].Skins;
                    foreach (var obj in _selectedObjects.Skip(1))
                        commonSkinNames = commonSkinNames.Intersect(obj.Skins);
                    foreach (var name in commonSkinNames.Order())
                        _skins.Add(new(name, _selectedObjects));

                    if (_selectedObjects.Length == 1)
                        _slotLayout = SlotLayoutModel.LoadForSkel(_selectedObjects[0].SkelPath);

                    RebuildSlots();

                    IEnumerable<int> commonTrackIndices = _selectedObjects[0].GetTrackIndices();
                    foreach (var obj in _selectedObjects.Skip(1))
                        commonTrackIndices = commonTrackIndices.Intersect(obj.GetTrackIndices());
                    foreach (var idx in commonTrackIndices.Order())
                        _animationTracks.Add(new(idx, _selectedObjects));

                    RebuildAnimationItems();
                }
                else
                {
                    UpdateHiddenSlotStats();
                }

                OnPropertyChanged();
            }
        }

        protected override void OnPropertyChanged(PropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            if (e.PropertyName == nameof(SelectedObjects))
            {
                OnPropertyChanged(nameof(Version));
                OnPropertyChanged(nameof(AssetsDir));
                OnPropertyChanged(nameof(SkelPath));
                OnPropertyChanged(nameof(AtlasPath));
                OnPropertyChanged(nameof(Name));
                OnPropertyChanged(nameof(FileVersion));

                OnPropertyChanged(nameof(IsShown));
                OnPropertyChanged(nameof(UsePma));
                OnPropertyChanged(nameof(Physics));
                OnPropertyChanged(nameof(TimeScale));

                OnPropertyChanged(nameof(Scale));
                OnPropertyChanged(nameof(FlipX));
                OnPropertyChanged(nameof(FlipY));
                OnPropertyChanged(nameof(X));
                OnPropertyChanged(nameof(Y));

                // 与 SelectedObjects 有关的无参命令要在此显式通知可执行性改变
                Cmd_EnableAllSkins.NotifyCanExecuteChanged();
                Cmd_DisableAllSkins.NotifyCanExecuteChanged();
                Cmd_EnableAllSlots.NotifyCanExecuteChanged();
                Cmd_DisableAllSlots.NotifyCanExecuteChanged();
                Cmd_CreateSlotGroup.NotifyCanExecuteChanged();
                Cmd_AppendTrack.NotifyCanExecuteChanged();

                OnPropertyChanged(nameof(DebugTexture));
                OnPropertyChanged(nameof(DebugBounds));
                OnPropertyChanged(nameof(DebugBones));
                OnPropertyChanged(nameof(DebugRegions));
                OnPropertyChanged(nameof(DebugMeshHulls));
                OnPropertyChanged(nameof(DebugMeshes));
                OnPropertyChanged(nameof(DebugBoundingBoxes));
                OnPropertyChanged(nameof(DebugPaths));
                OnPropertyChanged(nameof(DebugPoints));
                OnPropertyChanged(nameof(DebugClippings));
            }
        }

        public SpineVersion? Version
        {
            get
            {
                if (_selectedObjects.Length <= 0) return null;
                var val = _selectedObjects[0].Version;
                if (_selectedObjects.Skip(1).Any(it => it.Version != val)) return null;
                return val;
            }
        }

        public string? AssetsDir
        {
            get
            {
                if (_selectedObjects.Length <= 0) return null;
                var val = _selectedObjects[0].AssetsDir;
                if (_selectedObjects.Skip(1).Any(it => it.AssetsDir != val)) return null;
                return val;
            }
        }

        public string? SkelPath
        {
            get
            {
                if (_selectedObjects.Length <= 0) return null;
                var val = _selectedObjects[0].SkelPath;
                if (_selectedObjects.Skip(1).Any(it => it.SkelPath != val)) return null;
                return val;
            }
        }

        public string? AtlasPath
        {
            get
            {
                if (_selectedObjects.Length <= 0) return null;
                var val = _selectedObjects[0].AtlasPath;
                if (_selectedObjects.Skip(1).Any(it => it.AtlasPath != val)) return null;
                return val;
            }
        }

        public string? Name
        {
            get
            {
                if (_selectedObjects.Length <= 0) return null;
                var val = _selectedObjects[0].Name;
                if (_selectedObjects.Skip(1).Any(it => it.Name != val)) return null;
                return val;
            }
        }

        public string? FileVersion
        {
            get
            {
                if (_selectedObjects.Length <= 0) return null;
                var val = _selectedObjects[0].FileVersion;
                if (_selectedObjects.Skip(1).Any(it => it.FileVersion != val)) return null;
                return val;
            }
        }

        public bool? IsShown
        {
            get
            {
                if (_selectedObjects.Length <= 0) return null;
                var val = _selectedObjects[0].IsShown;
                if (_selectedObjects.Skip(1).Any(it => it.IsShown != val)) return null;
                return val;
            }

            set
            {
                if (_selectedObjects.Length <= 0) return;
                if (value is null) return;
                foreach (var sp in _selectedObjects) sp.IsShown = (bool)value;
                OnPropertyChanged();
            }
        }

        public bool? UsePma
        {
            get
            {
                if (_selectedObjects.Length <= 0) return null;
                var val = _selectedObjects[0].UsePma;
                if (_selectedObjects.Skip(1).Any(it => it.UsePma != val)) return null;
                return val;
            }

            set
            {
                if (_selectedObjects.Length <= 0) return;
                if (value is null) return;
                foreach (var sp in _selectedObjects) sp.UsePma = (bool)value;
                OnPropertyChanged();
            }
        }

        public ISkeleton.Physics? Physics
        {
            get
            {
                if (_selectedObjects.Length <= 0) return null;
                var val = _selectedObjects[0].Physics;
                if (_selectedObjects.Skip(1).Any(it => it.Physics != val)) return null;
                return val;
            }

            set
            {
                if (_selectedObjects.Length <= 0) return;
                if (value is null) return;
                foreach (var sp in _selectedObjects) sp.Physics = (ISkeleton.Physics)value;
                OnPropertyChanged();
            }
        }

        public float? TimeScale
        {
            get
            {
                if (_selectedObjects.Length <= 0) return null;
                var val = _selectedObjects[0].TimeScale;
                if (_selectedObjects.Skip(1).Any(it => it.TimeScale != val)) return null;
                return val;
            }

            set
            {
                if (_selectedObjects.Length <= 0) return;
                if (value is null) return;
                foreach (var sp in _selectedObjects) sp.TimeScale = (float)value;
                OnPropertyChanged();
            }
        }

        public float? Scale
        {
            get
            {
                if (_selectedObjects.Length <= 0) return null;
                var val = _selectedObjects[0].Scale;
                if (_selectedObjects.Skip(1).Any(it => it.Scale != val)) return null;
                return val;
            }

            set
            {
                if (_selectedObjects.Length <= 0) return;
                if (value is null) return;
                foreach (var sp in _selectedObjects) sp.Scale = (float)value;
                OnPropertyChanged();
            }
        }

        public bool? FlipX
        {
            get
            {
                if (_selectedObjects.Length <= 0) return null;
                var val = _selectedObjects[0].FlipX;
                if (_selectedObjects.Skip(1).Any(it => it.FlipX != val)) return null;
                return val;
            }

            set
            {
                if (_selectedObjects.Length <= 0) return;
                if (value is null) return;
                foreach (var sp in _selectedObjects) sp.FlipX = (bool)value;
                OnPropertyChanged();
            }
        }

        public bool? FlipY
        {
            get
            {
                if (_selectedObjects.Length <= 0) return null;
                var val = _selectedObjects[0].FlipY;
                if (_selectedObjects.Skip(1).Any(it => it.FlipY != val)) return null;
                return val;
            }

            set
            {
                if (_selectedObjects.Length <= 0) return;
                if (value is null) return;
                foreach (var sp in _selectedObjects) sp.FlipY = (bool)value;
                OnPropertyChanged();
            }
        }

        public float? X
        {
            get
            {
                if (_selectedObjects.Length <= 0) return null;
                var val = _selectedObjects[0].X;
                if (_selectedObjects.Skip(1).Any(it => it.X != val)) return null;
                return val;
            }

            set
            {
                if (_selectedObjects.Length <= 0) return;
                if (value is null) return;
                foreach (var sp in _selectedObjects) sp.X = (float)value;
                OnPropertyChanged();
            }
        }

        public float? Y
        {
            get
            {
                if (_selectedObjects.Length <= 0) return null;
                var val = _selectedObjects[0].Y;
                if (_selectedObjects.Skip(1).Any(it => it.Y != val)) return null;
                return val;
            }

            set
            {
                if (_selectedObjects.Length <= 0) return;
                if (value is null) return;
                foreach (var sp in _selectedObjects) sp.Y = (float)value;
                OnPropertyChanged();
            }
        }

        public ObservableCollection<SkinViewModel> Skins => _skins;

        public RelayCommand<IList?> Cmd_EnableSkins => _cmd_EnableSkins ??= new (
            args => { if (args is null) return; foreach (var s in args.OfType<SkinViewModel>()) s.Status = true; },
            args => { return args is not null && args.OfType<SkinViewModel>().Any(); }
        );
        private RelayCommand<IList?>? _cmd_EnableSkins;

        public RelayCommand<IList?> Cmd_DisableSkins => _cmd_DisableSkins ??= new (
            args => { if (args is null) return; foreach (var s in args.OfType<SkinViewModel>()) s.Status = false; },
            args => { return args is not null && args.OfType<SkinViewModel>().Any(); }
        );
        private RelayCommand<IList?>? _cmd_DisableSkins;

        public RelayCommand Cmd_EnableAllSkins => _cmd_EnableAllSkins ??= new(
            () => { if (_skins.Count <= 0) return; foreach (var s in _skins) s.Status = true; },
            () => { return _skins.Count > 0; }
        );
        private RelayCommand? _cmd_EnableAllSkins;

        public RelayCommand Cmd_DisableAllSkins => _cmd_DisableAllSkins ??= new(
            () => { if (_skins.Count <= 0) return; foreach (var s in _skins) s.Status = false; },
            () => { return _skins.Count > 0; }
        );
        private RelayCommand? _cmd_DisableAllSkins;

        public ObservableCollection<SlotViewModel> Slots => _slots;
        public ObservableCollection<object> SlotTreeNodes => _slotTreeNodes;

        public int TotalSlotCount
        {
            get => _totalSlotCount;
            private set => SetProperty(ref _totalSlotCount, value);
        }
        private int _totalSlotCount;

        public int HiddenSlotCount
        {
            get => _hiddenSlotCount;
            private set => SetProperty(ref _hiddenSlotCount, value);
        }
        private int _hiddenSlotCount;

        public string SlotFilterString
        {
            get => _slotFilterString;
            set
            {
                if (!SetProperty(ref _slotFilterString, value))
                    return;
                RebuildSlots();
            }
        }
        private string _slotFilterString = "";

        private void RebuildSlots()
        {
            _slots.Clear();
            _slotTreeNodes.Clear();

            if (_selectedObjects.Length <= 0)
            {
                UpdateHiddenSlotStats();
                return;
            }

            IEnumerable<string> commonSlotNames = _selectedObjects[0].Slots;
            foreach (var obj in _selectedObjects.Skip(1))
                commonSlotNames = commonSlotNames.Intersect(obj.Slots);

            var allOrdered = commonSlotNames.Order().ToList();
            var allSlotMap = new Dictionary<string, SlotViewModel>();

            foreach (var name in allOrdered)
            {
                _slotLayout.Aliases.TryGetValue(name, out var alias);
                var vm = new SlotViewModel(name, _selectedObjects, alias, OnSlotAliasChanged, OnSlotVisibilityChanged);
                allSlotMap[name] = vm;
                _slots.Add(vm);
            }

            bool hasFilter = !string.IsNullOrWhiteSpace(_slotFilterString);
            bool MatchesFilter(SlotViewModel vm) =>
                !hasFilter ||
                vm.SlotName.Contains(_slotFilterString, StringComparison.InvariantCultureIgnoreCase) ||
                vm.DisplayName.Contains(_slotFilterString, StringComparison.InvariantCultureIgnoreCase);

            var assigned = new HashSet<string>();

            foreach (var gModel in _slotLayout.Groups)
            {
                var gVm = new SlotGroupViewModel(gModel.Name, gModel.IsExpanded, SaveSlotLayout);
                foreach (var slotName in gModel.Slots)
                {
                    if (allSlotMap.TryGetValue(slotName, out var slotVm) && assigned.Add(slotName))
                    {
                        if (MatchesFilter(slotVm))
                        {
                            slotVm.ParentGroup = gVm;
                            gVm.Children.Add(slotVm);
                        }
                    }
                }
                gVm.RefreshAllVisible();
                if (!hasFilter || gVm.Children.Count > 0 || gVm.Name.Contains(_slotFilterString, StringComparison.InvariantCultureIgnoreCase))
                {
                    _slotTreeNodes.Add(gVm);
                }
            }

            foreach (var name in allOrdered)
            {
                if (assigned.Contains(name)) continue;
                var slotVm = allSlotMap[name];
                if (MatchesFilter(slotVm))
                {
                    slotVm.ParentGroup = null;
                    _slotTreeNodes.Add(slotVm);
                }
            }

            UpdateHiddenSlotStats();
        }

        private void OnSlotAliasChanged(string slotName, string? newAlias)
        {
            if (string.IsNullOrWhiteSpace(newAlias) || newAlias == slotName)
                _slotLayout.Aliases.Remove(slotName);
            else
                _slotLayout.Aliases[slotName] = newAlias.Trim();

            SaveSlotLayout();
        }

        private void OnSlotVisibilityChanged(SlotViewModel slot)
        {
            slot.ParentGroup?.RefreshAllVisible();
            UpdateHiddenSlotStats();
        }

        public void UpdateHiddenSlotStats()
        {
            TotalSlotCount = _slots.Count;
            HiddenSlotCount = _slots.Count(s => s.Visible == false);
        }

        public void SaveSlotLayout()
        {
            if (_selectedObjects.Length != 1) return;

            // 仅在无筛选状态下从当前树节点同步分组结构，避免筛选时丢失未显示项
            if (string.IsNullOrWhiteSpace(_slotFilterString))
            {
                _slotLayout.Groups = _slotTreeNodes
                    .OfType<SlotGroupViewModel>()
                    .Select(g => new SlotGroupModel
                    {
                        Name = g.Name,
                        IsExpanded = g.IsExpanded,
                        Slots = g.Children.Select(c => c.SlotName).ToList()
                    })
                    .ToList();
            }

            _slotLayout.SaveForSkel(_selectedObjects[0].SkelPath);
        }

        public void SetHoveredSlot(string? slotName)
        {
            foreach (var sp in _selectedObjects)
                sp.HoveredSlotName = slotName;
        }

        private SlotViewModel? _lastClickedSlot;

        private List<SlotViewModel> GetFlattenedVisibleSlots()
        {
            List<SlotViewModel> list = [];
            foreach (var node in _slotTreeNodes)
            {
                if (node is SlotGroupViewModel g)
                {
                    if (g.IsExpanded)
                        list.AddRange(g.Children);
                }
                else if (node is SlotViewModel sl)
                {
                    list.Add(sl);
                }
            }
            return list;
        }

        private void SyncSelectedSlotNamesToModels()
        {
            var names = _slots.Where(s => s.IsMultiSelected).Select(s => s.SlotName).ToArray();
            foreach (var sp in _selectedObjects)
                sp.SelectedSlotNames = names;
        }

        public List<SlotViewModel> GetSelectedSlots() => _slots.Where(s => s.IsMultiSelected).ToList();

        public void ClearSlotSelection()
        {
            foreach (var s in _slots) s.IsMultiSelected = false;
            _lastClickedSlot = null;
            SyncSelectedSlotNamesToModels();
        }

        public void SelectSlot(SlotViewModel slot, bool isCtrl, bool isShift)
        {
            if (isShift && _lastClickedSlot is not null)
            {
                var flat = GetFlattenedVisibleSlots();
                int i1 = flat.IndexOf(_lastClickedSlot);
                int i2 = flat.IndexOf(slot);
                if (i1 >= 0 && i2 >= 0)
                {
                    if (!isCtrl)
                        foreach (var s in _slots) s.IsMultiSelected = false;
                    int lo = Math.Min(i1, i2);
                    int hi = Math.Max(i1, i2);
                    for (int i = lo; i <= hi; i++)
                        flat[i].IsMultiSelected = true;
                    SyncSelectedSlotNamesToModels();
                    return;
                }
            }

            if (isCtrl)
            {
                slot.IsMultiSelected = !slot.IsMultiSelected;
                _lastClickedSlot = slot;
            }
            else
            {
                foreach (var s in _slots) s.IsMultiSelected = false;
                slot.IsMultiSelected = true;
                _lastClickedSlot = slot;
            }

            SyncSelectedSlotNamesToModels();
        }

        public void SelectSlotByName(string? slotName, bool isCtrl)
        {
            if (string.IsNullOrEmpty(slotName))
            {
                if (!isCtrl) ClearSlotSelection();
                return;
            }

            var vm = _slots.FirstOrDefault(s => s.SlotName == slotName);
            if (vm is not null)
            {
                SelectSlot(vm, isCtrl, false);
            }
            else
            {
                foreach (var sp in _selectedObjects)
                {
                    if (isCtrl)
                    {
                        var list = sp.SelectedSlotNames.ToList();
                        if (!list.Remove(slotName)) list.Add(slotName);
                        sp.SelectedSlotNames = list.ToArray();
                    }
                    else
                    {
                        sp.SelectedSlotNames = [slotName];
                    }
                }
            }
        }

        public void MoveSlotsToGroup(IEnumerable<SlotViewModel> slots, SlotGroupViewModel? targetGroup)
        {
            var items = slots.Distinct().ToList();
            if (items.Count == 0) return;

            bool movedAny = false;
            foreach (var slot in items)
            {
                if (slot.ParentGroup == targetGroup) continue;

                if (slot.ParentGroup is not null)
                {
                    var oldGroup = slot.ParentGroup;
                    oldGroup.Children.Remove(slot);
                    oldGroup.RefreshAllVisible();
                }
                else
                {
                    _slotTreeNodes.Remove(slot);
                }

                slot.ParentGroup = targetGroup;
                if (targetGroup is not null)
                {
                    targetGroup.Children.Add(slot);
                    targetGroup.IsExpanded = true;
                    targetGroup.RefreshAllVisible();
                }
                else
                {
                    _slotTreeNodes.Add(slot);
                }
                movedAny = true;
            }

            if (movedAny)
                SaveSlotLayout();
        }

        public SlotGroupViewModel? CreateSlotGroupWithSelection(IEnumerable<SlotViewModel>? extraSlots = null)
        {
            if (_selectedObjects.Length <= 0) return null;
            int idx = _slotTreeNodes.OfType<SlotGroupViewModel>().Count() + 1;
            var group = new SlotGroupViewModel($"Group {idx}", true, SaveSlotLayout);
            int insertPos = _slotTreeNodes.TakeWhile(n => n is SlotGroupViewModel).Count();
            _slotTreeNodes.Insert(insertPos, group);

            var selected = GetSelectedSlots();
            if (extraSlots is not null)
            {
                foreach (var sl in extraSlots)
                {
                    if (!selected.Contains(sl))
                        selected.Add(sl);
                }
            }

            if (selected.Count > 0)
                MoveSlotsToGroup(selected, group);
            else
                SaveSlotLayout();

            group.BeginEdit();
            return group;
        }

        public RelayCommand Cmd_CreateSlotGroup => _cmd_CreateSlotGroup ??= new(
            () => CreateSlotGroupWithSelection(),
            () => _selectedObjects.Length > 0
        );
        private RelayCommand? _cmd_CreateSlotGroup;

        public RelayCommand Cmd_HideSelectedSlots => _cmd_HideSelectedSlots ??= new(() =>
        {
            foreach (var sl in GetSelectedSlots())
                sl.Visible = false;
            UpdateHiddenSlotStats();
        });
        private RelayCommand? _cmd_HideSelectedSlots;

        public void DeleteSlotGroup(SlotGroupViewModel group)
        {
            if (!_slotTreeNodes.Contains(group)) return;
            var children = group.Children.ToList();
            group.Children.Clear();
            _slotTreeNodes.Remove(group);
            foreach (var child in children)
            {
                child.ParentGroup = null;
                _slotTreeNodes.Add(child);
            }
            SaveSlotLayout();
        }

        public void MoveSlotToGroup(SlotViewModel slot, SlotGroupViewModel? targetGroup)
        {
            if (slot.ParentGroup == targetGroup) return;

            if (slot.ParentGroup is not null)
            {
                var oldGroup = slot.ParentGroup;
                oldGroup.Children.Remove(slot);
                oldGroup.RefreshAllVisible();
            }
            else
            {
                _slotTreeNodes.Remove(slot);
            }

            slot.ParentGroup = targetGroup;
            if (targetGroup is not null)
            {
                targetGroup.Children.Add(slot);
                targetGroup.IsExpanded = true;
                targetGroup.RefreshAllVisible();
            }
            else
            {
                _slotTreeNodes.Add(slot);
            }

            SaveSlotLayout();
        }

        public void MoveGroup(SlotGroupViewModel srcGroup, SlotGroupViewModel dstGroup)
        {
            if (ReferenceEquals(srcGroup, dstGroup)) return;
            int srcIdx = _slotTreeNodes.IndexOf(srcGroup);
            int dstIdx = _slotTreeNodes.IndexOf(dstGroup);
            if (srcIdx < 0 || dstIdx < 0) return;
            _slotTreeNodes.Move(srcIdx, dstIdx);
            SaveSlotLayout();
        }

        public RelayCommand<IList?> Cmd_EnableSlots => _cmd_EnableSlots ??= new(
            args => { if (args is null) return; foreach (var s in args.OfType<SlotViewModel>()) s.Visible = true; },
            args => { return args is not null && args.OfType<SlotViewModel>().Any(); }
        );
        private RelayCommand<IList?>? _cmd_EnableSlots;

        public RelayCommand<IList?> Cmd_DisableSlots => _cmd_DisableSlots ??= new(
            args => { if (args is null) return; foreach (var s in args.OfType<SlotViewModel>()) s.Visible = false; },
            args => { return args is not null && args.OfType<SlotViewModel>().Any(); }
        );
        private RelayCommand<IList?>? _cmd_DisableSlots;

        public RelayCommand Cmd_EnableAllSlots => _cmd_EnableAllSlots ??= new(
            () => { if (_slots.Count <= 0) return; foreach (var s in _slots) s.Visible = true; UpdateHiddenSlotStats(); },
            () => { return _slots.Count > 0; }
        );
        private RelayCommand? _cmd_EnableAllSlots;

        public RelayCommand Cmd_DisableAllSlots => _cmd_DisableAllSlots ??= new(
            () => { if (_slots.Count <= 0) return; foreach (var s in _slots) s.Visible = false; UpdateHiddenSlotStats(); },
            () => { return _slots.Count > 0; }
        );
        private RelayCommand? _cmd_DisableAllSlots;

        public ObservableCollection<AnimationTrackViewModel> AnimationTracks => _animationTracks;
        public ObservableCollection<AnimationListItemViewModel> AnimationItems => _animationItems;

        public string AnimationCountText => $"{_animationItems.Count:D2}";

        private void RebuildAnimationItems()
        {
            _animationItems.Clear();
            if (_selectedObjects.Length <= 0)
            {
                OnPropertyChanged(nameof(AnimationCountText));
                return;
            }

            IEnumerable<string> animNames = _selectedObjects[0].Animations;
            foreach (var sp in _selectedObjects.Skip(1))
                animNames = animNames.Intersect(sp.Animations);

            var currentAnim = _selectedObjects[0].GetAnimation(0);
            if (_lastSingleAnimation is null && currentAnim is not null)
                _lastSingleAnimation = currentAnim;

            var activeTracks = _selectedObjects[0].GetTrackIndices()
                .Select(i => _selectedObjects[0].GetAnimation(i))
                .Where(n => !string.IsNullOrEmpty(n))
                .ToHashSet();

            int idx = 1;
            foreach (var name in animNames)
            {
                float dur = _selectedObjects[0].GetAnimationDuration(name);
                bool isActive = name == currentAnim;
                bool isMix = activeTracks.Count > 1 && activeTracks.Contains(name);
                _animationItems.Add(new AnimationListItemViewModel(idx++, name, dur, isActive, isMix));
            }
            OnPropertyChanged(nameof(AnimationCountText));
        }

        public RelayCommand<AnimationListItemViewModel?> Cmd_SelectAnimation => _cmd_SelectAnimation ??= new(item =>
        {
            if (item is null || _selectedObjects.Length <= 0) return;
            _lastSingleAnimation = item.Name;

            foreach (var sp in _selectedObjects)
            {
                foreach (var trIdx in sp.GetTrackIndices().Where(idx => idx > 0))
                    sp.ClearTrack(trIdx);
                sp.SetAnimation(0, item.Name);
            }

            foreach (var it in _animationItems)
                it.IsActive = ReferenceEquals(it, item);

            RebuildAnimationTracks();
        });
        private RelayCommand<AnimationListItemViewModel?>? _cmd_SelectAnimation;

        public RelayCommand<AnimationListItemViewModel?> Cmd_ToggleMixAnimation => _cmd_ToggleMixAnimation ??= new(item =>
        {
            if (item is null) return;
            item.IsMixSelected = !item.IsMixSelected;
        });
        private RelayCommand<AnimationListItemViewModel?>? _cmd_ToggleMixAnimation;

        public RelayCommand Cmd_PlayMixedAnimations => _cmd_PlayMixedAnimations ??= new(() =>
        {
            if (_selectedObjects.Length <= 0) return;
            var mixNames = _animationItems.Where(a => a.IsMixSelected).Select(a => a.Name).ToList();
            if (mixNames.Count == 0) return;

            foreach (var sp in _selectedObjects)
            {
                foreach (var trIdx in sp.GetTrackIndices())
                    sp.ClearTrack(trIdx);
                for (int i = 0; i < mixNames.Count; i++)
                    sp.SetAnimation(i, mixNames[i]);
            }

            foreach (var it in _animationItems)
                it.IsActive = false;

            RebuildAnimationTracks();
        });
        private RelayCommand? _cmd_PlayMixedAnimations;

        public RelayCommand Cmd_ClearMixedAnimations => _cmd_ClearMixedAnimations ??= new(() =>
        {
            foreach (var it in _animationItems)
                it.IsMixSelected = false;

            if (_selectedObjects.Length <= 0) return;

            var targetAnim = _lastSingleAnimation
                ?? _animationItems.FirstOrDefault(a => a.IsActive)?.Name
                ?? _animationItems.FirstOrDefault()?.Name;

            foreach (var sp in _selectedObjects)
            {
                foreach (var trIdx in sp.GetTrackIndices())
                    sp.ClearTrack(trIdx);
                if (!string.IsNullOrEmpty(targetAnim))
                    sp.SetAnimation(0, targetAnim);
            }

            foreach (var it in _animationItems)
                it.IsActive = it.Name == targetAnim;

            RebuildAnimationTracks();
        });
        private RelayCommand? _cmd_ClearMixedAnimations;

        public RelayCommand Cmd_AppendTrack => _cmd_AppendTrack ??= new(
            () =>
            {
                if (_selectedObjects.Length != 1) return;
                var sp = _selectedObjects[0];
                if (sp.Animations.Length <= 0) return;
                sp.SetAnimation(sp.GetTrackIndices().LastOrDefault(-1) + 1, sp.Animations[0]);

                RebuildAnimationTracks();
            },
            () => { return _selectedObjects.Length == 1; }
        );
        private RelayCommand? _cmd_AppendTrack;

        public RelayCommand<IList?> Cmd_InsertTrack => _cmd_InsertTrack ??= new(
            args =>
            {
                if (_selectedObjects.Length != 1) return;
                var sp = _selectedObjects[0];

                if (sp.Animations.Length <= 0) return;
                if (args is null) return;
                if (args.Count != 1) return;
                if (args[0] is not AnimationTrackViewModel vm) return;
                var trIdx = vm.TrackIndex;

                if (trIdx <= 0) return;
                if (sp.GetTrackIndices().Contains(trIdx - 1)) return;
                sp.SetAnimation(trIdx - 1, sp.Animations[0]);

                RebuildAnimationTracks();
            },
            args =>
            {
                if (_selectedObjects.Length != 1) return false;
                var sp = _selectedObjects[0];

                if (sp.Animations.Length <= 0) return false;
                if (args is null) return false;
                if (args.Count != 1) return false;
                if (args[0] is not AnimationTrackViewModel vm) return false;
                var idx = vm.TrackIndex;

                if (idx <= 0) return false;
                if (sp.GetTrackIndices().Contains(idx - 1)) return false;
                return true;
            }
        );
        private RelayCommand<IList?>? _cmd_InsertTrack;

        public RelayCommand<IList?> Cmd_ClearTrack => _cmd_ClearTrack ??= new(
            args =>
            {
                if (_selectedObjects.Length <= 0) return;
                if (args is null) return;
                if (args.Count <= 0) return;

                foreach (var vm in args.OfType<AnimationTrackViewModel>())
                    foreach (var sp in _selectedObjects)
                        sp.ClearTrack(vm.TrackIndex);

                RebuildAnimationTracks();
            },
            args =>
            {
                if (_selectedObjects.Length <= 0) return false;
                if (args is null) return false;
                if (args.Count <= 0) return false;
                return true;
            }
        );
        private RelayCommand<IList?>? _cmd_ClearTrack;

        private void RebuildAnimationTracks()
        {
            _animationTracks.Clear();
            IEnumerable<int> commonTrackIndices = _selectedObjects[0].GetTrackIndices();
            foreach (var obj in _selectedObjects.Skip(1)) commonTrackIndices = commonTrackIndices.Intersect(obj.GetTrackIndices());
            foreach (var idx in commonTrackIndices) _animationTracks.Add(new(idx, _selectedObjects));
        }

        public bool? DebugTexture
        {
            get
            {
                if (_selectedObjects.Length <= 0) return null;
                var val = _selectedObjects[0].DebugTexture;
                if (_selectedObjects.Skip(1).Any(it => it.DebugTexture != val)) return null;
                return val;
            }

            set
            {
                if (_selectedObjects.Length <= 0) return;
                if (value is null) return;
                foreach (var sp in _selectedObjects) sp.DebugTexture = (bool)value;
                OnPropertyChanged();
            }
        }

        public bool? DebugBounds
        {
            get
            {
                if (_selectedObjects.Length <= 0) return null;
                var val = _selectedObjects[0].DebugBounds;
                if (_selectedObjects.Skip(1).Any(it => it.DebugBounds != val)) return null;
                return val;
            }

            set
            {
                if (_selectedObjects.Length <= 0) return;
                if (value is null) return;
                foreach (var sp in _selectedObjects) sp.DebugBounds = (bool)value;
                OnPropertyChanged();
            }
        }

        public bool? DebugBones
        {
            get
            {
                if (_selectedObjects.Length <= 0) return null;
                var val = _selectedObjects[0].DebugBones;
                if (_selectedObjects.Skip(1).Any(it => it.DebugBones != val)) return null;
                return val;
            }

            set
            {
                if (_selectedObjects.Length <= 0) return;
                if (value is null) return;
                foreach (var sp in _selectedObjects) sp.DebugBones = (bool)value;
                OnPropertyChanged();
            }
        }

        public bool? DebugRegions
        {
            get
            {
                if (_selectedObjects.Length <= 0) return null;
                var val = _selectedObjects[0].DebugRegions;
                if (_selectedObjects.Skip(1).Any(it => it.DebugRegions != val)) return null;
                return val;
            }

            set
            {
                if (_selectedObjects.Length <= 0) return;
                if (value is null) return;
                foreach (var sp in _selectedObjects) sp.DebugRegions = (bool)value;
                OnPropertyChanged();
            }
        }

        public bool? DebugMeshHulls
        {
            get
            {
                if (_selectedObjects.Length <= 0) return null;
                var val = _selectedObjects[0].DebugMeshHulls;
                if (_selectedObjects.Skip(1).Any(it => it.DebugMeshHulls != val)) return null;
                return val;
            }

            set
            {
                if (_selectedObjects.Length <= 0) return;
                if (value is null) return;
                foreach (var sp in _selectedObjects) sp.DebugMeshHulls = (bool)value;
                OnPropertyChanged();
            }
        }

        public bool? DebugMeshes
        {
            get
            {
                if (_selectedObjects.Length <= 0) return null;
                var val = _selectedObjects[0].DebugMeshes;
                if (_selectedObjects.Skip(1).Any(it => it.DebugMeshes != val)) return null;
                return val;
            }

            set
            {
                if (_selectedObjects.Length <= 0) return;
                if (value is null) return;
                foreach (var sp in _selectedObjects) sp.DebugMeshes = (bool)value;
                OnPropertyChanged();
            }
        }

        public bool? DebugBoundingBoxes
        {
            get
            {
                if (_selectedObjects.Length <= 0) return null;
                var val = _selectedObjects[0].DebugBoundingBoxes;
                if (_selectedObjects.Skip(1).Any(it => it.DebugBoundingBoxes != val)) return null;
                return val;
            }

            set
            {
                if (_selectedObjects.Length <= 0) return;
                if (value is null) return;
                foreach (var sp in _selectedObjects) sp.DebugBoundingBoxes = (bool)value;
                OnPropertyChanged();
            }
        }

        public bool? DebugPaths
        {
            get
            {
                if (_selectedObjects.Length <= 0) return null;
                var val = _selectedObjects[0].DebugPaths;
                if (_selectedObjects.Skip(1).Any(it => it.DebugPaths != val)) return null;
                return val;
            }

            set
            {
                if (_selectedObjects.Length <= 0) return;
                if (value is null) return;
                foreach (var sp in _selectedObjects) sp.DebugPaths = (bool)value;
                OnPropertyChanged();
            }
        }

        public bool? DebugPoints
        {
            get
            {
                if (_selectedObjects.Length <= 0) return null;
                var val = _selectedObjects[0].DebugPoints;
                if (_selectedObjects.Skip(1).Any(it => it.DebugPoints != val)) return null;
                return val;
            }

            set
            {
                if (_selectedObjects.Length <= 0) return;
                if (value is null) return;
                foreach (var sp in _selectedObjects) sp.DebugPoints = (bool)value;
                OnPropertyChanged();
            }
        }

        public bool? DebugClippings
        {
            get
            {
                if (_selectedObjects.Length <= 0) return null;
                var val = _selectedObjects[0].DebugClippings;
                if (_selectedObjects.Skip(1).Any(it => it.DebugClippings != val)) return null;
                return val;
            }

            set
            {
                if (_selectedObjects.Length <= 0) return;
                if (value is null) return;
                foreach (var sp in _selectedObjects) sp.DebugClippings = (bool)value;
                OnPropertyChanged();
            }
        }

        private static readonly Dictionary<string, string> _singleModelPropertyMap = new()
        {
            { nameof(SpineObjectModel.IsShown), nameof(IsShown) },
            { nameof(SpineObjectModel.UsePma), nameof(UsePma) },
            { nameof(SpineObjectModel.Physics), nameof(Physics) },
            { nameof(SpineObjectModel.TimeScale), nameof(TimeScale) },

            { nameof(SpineObjectModel.Scale), nameof(Scale) },
            { nameof(SpineObjectModel.FlipX), nameof(FlipX) },
            { nameof(SpineObjectModel.FlipY), nameof(FlipY) },
            { nameof(SpineObjectModel.X), nameof(X) },
            { nameof(SpineObjectModel.Y), nameof(Y) },

            // XXX: 由于动画轨道变化不好进行事件监听, 目前 SpineObjectModel 暂未实现 Skins/Slots/AnimationTracks 属性变化事件
            // 部分历史修改过程见 [2306fea](https://github.com/ww-rm/SpineViewer/commit/2306fea0743183e9e375fd243d90040ff827d43e)
            // 因为 Skins/Slots/AnimationTracks 目前只通过属性面板进行切换, 因此可以不考虑其他地方对该属性的修改产生变化

            { nameof(SpineObjectModel.DebugTexture), nameof(DebugTexture) },
            { nameof(SpineObjectModel.DebugBounds), nameof(DebugBounds) },
            { nameof(SpineObjectModel.DebugBones), nameof(DebugBones) },
            { nameof(SpineObjectModel.DebugRegions), nameof(DebugRegions) },
            { nameof(SpineObjectModel.DebugMeshHulls), nameof(DebugMeshHulls) },
            { nameof(SpineObjectModel.DebugMeshes), nameof(DebugMeshes) },
            { nameof(SpineObjectModel.DebugBoundingBoxes), nameof(DebugBoundingBoxes) },
            { nameof(SpineObjectModel.DebugPaths), nameof(DebugPaths) },
            { nameof(SpineObjectModel.DebugPoints), nameof(DebugPoints) },
            { nameof(SpineObjectModel.DebugClippings), nameof(DebugClippings) },
        };

        /// <summary>
        /// 监听单个模型属性发生变化, 则更新聚合属性值
        /// </summary>
        private void SingleModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (_singleModelPropertyMap.TryGetValue(e.PropertyName, out var targetProperty))
            {
                OnPropertyChanged(targetProperty);
            }
        }

        public class SkinViewModel : ObservableObject
        {
            private readonly SpineObjectModel[] _spines;
            private readonly string _name;

            public SkinViewModel(string name, SpineObjectModel[] spines)
            {
                _spines = spines;
                _name = name;
            }

            public string Name => _name;

            public bool? Status
            {
                get
                {
                    if (_spines.Length <= 0) return null;
                    var val = _spines[0].GetSkinStatus(_name);
                    if (_spines.Skip(1).Any(it => it.GetSkinStatus(_name) != val)) return null;
                    return val;
                }

                set
                {
                    if (_spines.Length <= 0) return;
                    if (value is null) return;
                    bool changed = false;
                    foreach (var sp in _spines) if (sp.SetSkinStatus(_name, (bool)value)) changed = true;
                    if (changed) OnPropertyChanged();
                }
            }
        }

        public class AnimationTrackViewModel : ObservableObject
        {
            private readonly SpineObjectModel[] _spines;
            private readonly string[] _animationNames = [];
            private readonly int _trackIndex;

            public AnimationTrackViewModel(int trackIndex, SpineObjectModel[] spines)
            {
                _spines = spines;
                _trackIndex = trackIndex;

                if (_spines.Length > 0)
                {
                    IEnumerable<string> animationNames = _spines[0].Animations;
                    foreach (var sp in _spines.Skip(1))
                        animationNames = animationNames.Union(sp.Animations);
                    _animationNames = animationNames.ToArray();
                }
            }

            public IReadOnlyList<string> AnimationNames => _animationNames;

            public int TrackIndex => _trackIndex;

            public float? AnimationDuration
            {
                get
                {
                    if (_spines.Length <= 0) return null;
                    var ani = _spines[0].GetAnimation(_trackIndex);
                    if (ani is null) return null;
                    var val = _spines[0].GetAnimationDuration(ani);
                    foreach (var sp in _spines.Skip(1))
                    {
                        var a = sp.GetAnimation(_trackIndex);
                        if (a is null) return null;
                        if (sp.GetAnimationDuration(a) != val) return null;
                    }
                    return val;
                }
            }

            public string? AnimationName
            {
                get
                {
                    // XXX: 空轨道和多选不相同都会返回 null
                    if (_spines.Length <= 0) return null;
                    var val = _spines[0].GetAnimation(_trackIndex);
                    if (_spines.Skip(1).Any(it => it.GetAnimation(_trackIndex) != val)) return null;
                    return val;
                }

                set
                {
                    if (_spines.Length <= 0) return;
                    if (value is null) return;
                    foreach (var sp in _spines) sp.SetAnimation(_trackIndex, value);
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(AnimationDuration));
                }
            }

            public float? TrackTimeScale
            {
                get
                {
                    // XXX: 空轨道和多选不相同都会返回 null
                    if (_spines.Length <= 0) return null;
                    var val = _spines[0].GetTrackTimeScale(_trackIndex);
                    if (_spines.Skip(1).Any(it => it.GetTrackTimeScale(_trackIndex) != val)) return null;
                    return val;
                }

                set
                {
                    if (_spines.Length <= 0) return;
                    if (value is null) return;
                    foreach (var sp in _spines) sp.SetTrackTimeScale(_trackIndex, (float)value);
                    OnPropertyChanged();
                }
            }

            public float? TrackAlpha
            {
                get
                {
                    // XXX: 空轨道和多选不相同都会返回 null
                    if (_spines.Length <= 0) return null;
                    var val = _spines[0].GetTrackAlpha(_trackIndex);
                    if (_spines.Skip(1).Any(it => it.GetTrackAlpha(_trackIndex) != val)) return null;
                    return val;
                }

                set
                {
                    if (_spines.Length <= 0) return;
                    if (value is null) return;
                    foreach (var sp in _spines) sp.SetTrackAlpha(_trackIndex, (float)value);
                    OnPropertyChanged();
                }
            }
        }
    }

    public class SlotGroupViewModel : ObservableObject
    {
        private readonly Action _onChanged;
        private string _name;
        private bool _isExpanded;
        private bool _isEditing;
        private string _editText = "";

        public SlotGroupViewModel(string name, bool isExpanded, Action onChanged)
        {
            _name = name;
            _isExpanded = isExpanded;
            _onChanged = onChanged;
            Children.CollectionChanged += (_, _) =>
            {
                OnPropertyChanged(nameof(CountText));
                RefreshAllVisible();
            };
        }

        public ObservableCollection<SlotViewModel> Children { get; } = [];

        public string Name
        {
            get => _name;
            set
            {
                if (string.IsNullOrWhiteSpace(value)) return;
                if (SetProperty(ref _name, value.Trim()))
                    _onChanged();
            }
        }

        public bool IsExpanded
        {
            get => _isExpanded;
            set
            {
                if (SetProperty(ref _isExpanded, value))
                    _onChanged();
            }
        }

        public bool IsEditing
        {
            get => _isEditing;
            set => SetProperty(ref _isEditing, value);
        }

        public string EditText
        {
            get => _editText;
            set => SetProperty(ref _editText, value);
        }

        public string CountText => $"({Children.Count})";

        public bool? AllVisible
        {
            get
            {
                if (Children.Count == 0) return true;
                bool allTrue = Children.All(c => c.Visible == true);
                if (allTrue) return true;
                bool allFalse = Children.All(c => c.Visible == false);
                if (allFalse) return false;
                return null;
            }
            set
            {
                if (value is null) return;
                foreach (var c in Children) c.Visible = value;
                OnPropertyChanged();
            }
        }

        public void RefreshAllVisible() => OnPropertyChanged(nameof(AllVisible));

        public void BeginEdit()
        {
            EditText = Name;
            IsEditing = true;
        }

        public void CommitEdit()
        {
            if (!IsEditing) return;
            IsEditing = false;
            if (!string.IsNullOrWhiteSpace(EditText))
                Name = EditText;
        }

        public void CancelEdit()
        {
            IsEditing = false;
        }
    }

    public class SlotViewModel : ObservableObject
    {
        private readonly SpineObjectModel[] _spines;
        private readonly string _slotName;
        private readonly Action<string, string?> _onAliasChanged;
        private readonly Action<SlotViewModel> _onVisibilityChanged;
        private string? _alias;
        private bool _isEditing;
        private bool _isMultiSelected;
        private string _editText = "";

        public SlotViewModel(
            string slotName,
            SpineObjectModel[] spines,
            string? alias,
            Action<string, string?> onAliasChanged,
            Action<SlotViewModel> onVisibilityChanged)
        {
            _spines = spines;
            _slotName = slotName;
            _alias = alias;
            _onAliasChanged = onAliasChanged;
            _onVisibilityChanged = onVisibilityChanged;
        }

        public SlotGroupViewModel? ParentGroup { get; set; }

        public string SlotName => _slotName;

        public string DisplayName => string.IsNullOrWhiteSpace(_alias) ? _slotName : _alias;

        public string ToolTipText => string.IsNullOrWhiteSpace(_alias) ? _slotName : $"{_alias} ({_slotName})";

        public bool IsEditing
        {
            get => _isEditing;
            set => SetProperty(ref _isEditing, value);
        }

        public bool IsMultiSelected
        {
            get => _isMultiSelected;
            set => SetProperty(ref _isMultiSelected, value);
        }

        public string EditText
        {
            get => _editText;
            set => SetProperty(ref _editText, value);
        }

        public void BeginEdit()
        {
            EditText = DisplayName;
            IsEditing = true;
        }

        public void CommitEdit()
        {
            if (!IsEditing) return;
            IsEditing = false;
            var trimmed = EditText?.Trim();
            _alias = string.IsNullOrWhiteSpace(trimmed) || trimmed == _slotName ? null : trimmed;
            OnPropertyChanged(nameof(DisplayName));
            OnPropertyChanged(nameof(ToolTipText));
            _onAliasChanged(_slotName, _alias);
        }

        public void CancelEdit()
        {
            IsEditing = false;
        }

        public bool? Visible
        {
            get
            {
                if (_spines.Length <= 0) return null;
                var val = _spines[0].GetSlotVisible(_slotName);
                if (_spines.Skip(1).Any(it => it.GetSlotVisible(_slotName) != val)) return null;
                return val;
            }

            set
            {
                if (_spines.Length <= 0) return;
                if (value is null) return;
                bool changed = false;
                foreach (var sp in _spines) if (sp.SetSlotVisible(_slotName, (bool)value)) changed = true;
                if (changed)
                {
                    OnPropertyChanged();
                    _onVisibilityChanged(this);
                }
            }
        }
    }


    public class AnimationListItemViewModel : ObservableObject
    {
        private bool _isActive;
        private bool _isMixSelected;

        public AnimationListItemViewModel(int index, string name, float duration, bool isActive, bool isMixSelected)
        {
            Index = index;
            Name = name;
            Duration = duration;
            _isActive = isActive;
            _isMixSelected = isMixSelected;
        }

        public int Index { get; }
        public string IndexText => $"{Index:D2}";
        public string Name { get; }
        public float Duration { get; }
        public string DurationText => $"{Duration:F1}s";

        public bool IsActive
        {
            get => _isActive;
            set => SetProperty(ref _isActive, value);
        }

        public bool IsMixSelected
        {
            get => _isMixSelected;
            set => SetProperty(ref _isMixSelected, value);
        }
    }
}
