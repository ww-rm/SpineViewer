using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Spine.Interfaces;
using SpineRuntime43;

namespace Spine.Implementations.V43
{
    internal sealed class Bone43(Bone innerObject, Bone43? parent = null) : IBone
    {
        private readonly Bone _o = innerObject;
        private readonly Bone43? _parent = parent;

        public Bone InnerObject => _o;

        public string Name => _o.Data.Name;
        public int Index => _o.Data.Index;

        public IBone? Parent => _parent;
        public bool Active => _o.Active;
        public float Length => _o.Data.Length;
        public float WorldX => _o.Pose.WorldX;
        public float WorldY => _o.Pose.WorldX;
        public float A => _o.Pose.A;
        public float B => _o.Pose.B;
        public float C => _o.Pose.C;
        public float D => _o.Pose.D;

        public override string ToString() => _o.ToString();
    }
}
