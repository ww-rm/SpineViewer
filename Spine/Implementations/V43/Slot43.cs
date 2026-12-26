using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Spine.Utils;
using SpineRuntime43;
using Spine.Interfaces;
using Spine.Interfaces.Attachments;

namespace Spine.Implementations.V43
{
    internal sealed class Slot43 : ISlot
    {
        private readonly Slot _o;
        private readonly SpineObjectData43 _data;

        private readonly Bone43 _bone;
        private readonly SFML.Graphics.BlendMode _blendMode;

        public Slot43(Slot innerObject, SpineObjectData43 data, Bone43 bone)
        {
            _o = innerObject;
            _data = data;

            _bone = bone;
            _blendMode = _o.Data.BlendMode switch
            {
                BlendMode.Normal => SFMLBlendMode.NormalPma,
                BlendMode.Additive => SFMLBlendMode.AdditivePma,
                BlendMode.Multiply => SFMLBlendMode.MultiplyPma,
                BlendMode.Screen => SFMLBlendMode.ScreenPma,
                _ => throw new NotImplementedException($"{_o.Data.BlendMode}"),
            };
        }

        public Slot InnerObject => _o;

        public string Name => _o.Data.Name;
        public int Index => _o.Data.Index;
        public SFML.Graphics.BlendMode Blend => _blendMode;

        public float R { get => _o.Pose.GetColor().r; set { var v = _o.Pose.GetColor(); v.r = value; _o.Pose.SetColor(v); } }
        public float G { get => _o.Pose.GetColor().g; set { var v = _o.Pose.GetColor(); v.g = value; _o.Pose.SetColor(v); } }
        public float B { get => _o.Pose.GetColor().b; set { var v = _o.Pose.GetColor(); v.b = value; _o.Pose.SetColor(v); } }
        public float A { get => _o.Pose.GetColor().a; set { var v = _o.Pose.GetColor(); v.a = value; _o.Pose.SetColor(v); } }
        public IBone Bone => _bone;

        public IAttachment? Attachment
        { 
            get
            {
                if (_o.Pose.Attachment is Attachment att)
                {
                    return _data.GetAttachment(att);
                }
                return null;
            }

            //set
            //{
            //    if (value is null)
            //    {
            //        _o.Attachment = null;
            //        return;
            //    }
            //    if (value is Attachments.Attachment43 att)
            //    {
            //        _o.Attachment = att.InnerObject;
            //        return;
            //    }
            //    throw new ArgumentException($"Received {value.GetType().Name}", nameof(value));
            //}
        }

        public bool Disabled { get; set; }

        public override string ToString() => _o.ToString();
    }
}
