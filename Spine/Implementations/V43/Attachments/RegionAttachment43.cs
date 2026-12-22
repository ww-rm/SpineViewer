using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Spine.Implementations.V43;
using Spine.Interfaces;
using Spine.Interfaces.Attachments;
using SpineRuntime43;

namespace Spine.Implementations.V43.Attachments
{
    internal sealed class RegionAttachment43(RegionAttachment innerObject) : 
        Attachment43(innerObject), 
        IRegionAttachment
    {
        private readonly RegionAttachment _o = innerObject;

        public override RegionAttachment InnerObject => _o;

        public override int ComputeWorldVertices(ISlot slot, ref float[] worldVertices)
        {
            if (slot is Slot43 st)
            {
                if (worldVertices.Length < 8) worldVertices = new float[8];
                _o.ComputeWorldVertices(st.InnerObject, worldVertices, 0);
                return 8;
            }
            throw new ArgumentException($"Invalid slot type. Expected {nameof(Slot43)}, but received {slot.GetType().Name}", nameof(slot));
        }

        public float R { get => _o.GetColor().r; set { var v = _o.GetColor(); v.r = value; _o.SetColor(v); } }
        public float G { get => _o.GetColor().g; set { var v = _o.GetColor(); v.g = value; _o.SetColor(v); } }
        public float B { get => _o.GetColor().b; set { var v = _o.GetColor(); v.b = value; _o.SetColor(v); } }
        public float A { get => _o.GetColor().a; set { var v = _o.GetColor(); v.a = value; _o.SetColor(v); } }

        public SFML.Graphics.Texture? GetRendererObject(ISlot slot)
        {
            if (slot is Slot43 st)
            { 
                var seq = _o.Sequence;
                var seqIdx = seq.ResolveIndex(st.InnerObject.AppliedPose);
                var region = seq.GetRegion(seqIdx);
                return (region as AtlasRegion)?.page?.rendererObject as SFML.Graphics.Texture;
            }
            throw new ArgumentException($"Invalid slot type. Expected {nameof(Slot43)}, but received {slot.GetType().Name}", nameof(slot));
        }

        public float[] GetUVs(ISlot slot)
        {
            if (slot is Slot43 st)
            {
                var seq = _o.Sequence;
                var seqIdx = seq.ResolveIndex(st.InnerObject.AppliedPose);
                return seq.GetUVs(seqIdx);
            }
            throw new ArgumentException($"Invalid slot type. Expected {nameof(Slot43)}, but received {slot.GetType().Name}", nameof(slot));
        }
    }
}
