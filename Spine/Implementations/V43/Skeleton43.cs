using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Collections.Frozen;
using System.Collections.Immutable;
using SpineRuntime43;
using Spine.Interfaces;

namespace Spine.Implementations.V43
{
    internal sealed class Skeleton43 : ISkeleton
    {
        private static readonly FrozenDictionary<ISkeleton.Physics, Physics> _physicsMapping = new Dictionary<ISkeleton.Physics, Physics>()
        {
            [ISkeleton.Physics.None] = Physics.None,
            [ISkeleton.Physics.Reset] = Physics.Reset,
            [ISkeleton.Physics.Update] = Physics.Update,
            [ISkeleton.Physics.Pose] = Physics.Pose,
        }.ToFrozenDictionary();

        private readonly Skeleton _o;
        private readonly SpineObjectData43 _data;

        private readonly ImmutableArray<IBone> _bones;
        private readonly FrozenDictionary<string, IBone> _bonesByName;
        private readonly ImmutableArray<ISlot> _slots;
        private readonly FrozenDictionary<string, ISlot> _slotsByName;

        private Skin43? _skin;

        public Skeleton43(Skeleton innerObject, SpineObjectData43 data)
        {
            _o = innerObject;
            _data = data;

            List<Bone43> bones = [];
            Dictionary<string, IBone> bonesByName = [];
            foreach (var b in _o.Bones)
            {
                var bone = new Bone43(b, b.Parent is null ? null : bones[b.Parent.Data.Index]);
                bones.Add(bone);
                bonesByName[bone.Name] = bone;
            }
            _bones = bones.Cast<IBone>().ToImmutableArray();
            _bonesByName = bonesByName.ToFrozenDictionary();

            List<Slot43> slots = [];
            Dictionary<string, ISlot> slotsByName = [];
            foreach (var s in _o.Slots)
            {
                var slot = new Slot43(s, _data, bones[s.Bone.Data.Index]);
                slots.Add(slot);
                slotsByName[slot.Name] = slot;
            }
            _slots = slots.Cast<ISlot>().ToImmutableArray();
            _slotsByName = slotsByName.ToFrozenDictionary();
        }

        public Skeleton InnerObject => _o;

        public string Name => _o.Data.Name;
        public float R { get => _o.GetColor().r; set { var v = _o.GetColor(); v.r = value; _o.SetColor(v); } }
        public float G { get => _o.GetColor().g; set { var v = _o.GetColor(); v.g = value; _o.SetColor(v); } }
        public float B { get => _o.GetColor().b; set { var v = _o.GetColor(); v.b = value; _o.SetColor(v); } }
        public float A { get => _o.GetColor().a; set { var v = _o.GetColor(); v.a = value; _o.SetColor(v); } }
        public float X { get => _o.X; set => _o.X = value; }
        public float Y { get => _o.Y; set => _o.Y = value; }
        public float ScaleX { get => _o.ScaleX; set => _o.ScaleX = value; }
        public float ScaleY { get => _o.ScaleY; set => _o.ScaleY = value; }

        public ImmutableArray<IBone> Bones => _bones;
        public FrozenDictionary<string, IBone> BonesByName => _bonesByName;
        public ImmutableArray<ISlot> Slots => _slots;
        public FrozenDictionary<string, ISlot> SlotsByName => _slotsByName;

        public ISkin? Skin 
        {
            get => _skin;
            set
            {
                if (value is null)
                {
                    _o.Skin = null;
                    _skin = null;
                    return;
                }
                if (value is Skin43 sk)
                {
                    _o.Skin = sk.InnerObject;
                    _skin = sk;
                    return;
                }
                throw new ArgumentException($"Received {value.GetType().Name}", nameof(value));
            }
        }

        public IEnumerable<ISlot> IterDrawOrder() => _o.DrawOrder.AppliedPose.Select(s => _slots[s.Data.Index]);
        public void UpdateCache() => _o.UpdateCache();
        public void UpdateWorldTransform(ISkeleton.Physics physics) => _o.UpdateWorldTransform(_physicsMapping[physics]);
        public void SetToSetupPose() => _o.SetupPose();
        public void SetBonesToSetupPose() => _o.SetupPoseBones();
        public void SetSlotsToSetupPose() => _o.SetupPoseSlots();
        public void Update(float delta) => _o.Update(delta);

        public override string ToString() => _o.ToString();
    }
}
