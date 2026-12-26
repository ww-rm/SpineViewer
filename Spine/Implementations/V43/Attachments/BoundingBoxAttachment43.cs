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
    internal sealed class BoundingBoxAttachment43(BoundingBoxAttachment innerObject) : 
        Attachment43(innerObject), 
        IBoundingBoxAttachment
    {
        private readonly BoundingBoxAttachment _o = innerObject;

        public override BoundingBoxAttachment InnerObject => _o;

        public override int ComputeWorldVertices(ISlot slot, ref float[] worldVertices)
        {
            if (slot is Slot43 st)
            {
                var length = _o.WorldVerticesLength;
                if (worldVertices.Length < length) worldVertices = new float[length];
                _o.ComputeWorldVertices(st.InnerObject, worldVertices);
                return length;
            }
            throw new ArgumentException($"Invalid slot type. Expected {nameof(Slot43)}, but received {slot.GetType().Name}", nameof(slot));
        }
    }
}
