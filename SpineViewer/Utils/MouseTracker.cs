using SpineViewer.Natives;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Media3D;

namespace SpineViewer.Utils
{
    /// <summary>
    /// 屏幕鼠标跟踪状态计算
    /// </summary>
    public class MouseTracker
    {
        private readonly Vector2 _size;
        private readonly Vector2 _center;

        private Vector2 _target;
        private Vector2 _targetSize;

        private float _velocity = 5f;

        /// <summary>
        /// 构造函数, 指定要追踪的屏幕像素范围
        /// </summary>
        public MouseTracker(int left, int top, int width, int height)
        {
            Vector2 leftTop = new(left, top);
            _size = new(width, height);

            _center = leftTop + _size / 2;
            _targetSize = _size / 100;
            _target = _center;
        }

        /// <summary>
        /// 跟踪范围的屏幕像素中心点, 可以认为是源点
        /// </summary>
        public Vector2 Center { get => _center; }

        /// <summary>
        /// 跟踪范围的屏幕像素大小
        /// </summary>
        public Vector2 Size { get => _size; }

        /// <summary>
        /// 当前映射的目标点位置
        /// </summary>
        public Vector2 Target { get => _target; }

        /// <summary>
        /// 映射的目标点大小范围, 值代表相对于 <see cref="Size"/> 的比例
        /// </summary>
        public Vector2 TargetSize
        {
            get => _targetSize / _size;
            set => _targetSize = _size * value;
        }

        /// <summary>
        /// 跟踪速度
        /// </summary>
        public float Velocity { get => _velocity; set => _velocity = MathF.Max(value, 0.01f); }

        /// <summary>
        /// 偏移量, 等价于 <c><see cref="Target"/> - <see cref="Center"/></c>
        /// </summary>
        public Vector2 Offset { get => _target -  _center; }

        /// <summary>
        /// 重置目标至中心点
        /// </summary>
        public void Reset()
        {
            _target = _center;
        }

        /// <summary>
        /// 更新状态
        /// </summary>
        /// <param name="deltaTime">时间秒数</param>
        public void Update(float deltaTime)
        {
            Vector2 target;

            User32.GetMouseScreenPosition(out var x, out var y);
            var mpt = new Vector2(x, y);

            var normDirection = (mpt - _center) / _size;
            if (MathF.Abs(normDirection.X) > 0.5f || MathF.Abs(normDirection.Y) > 0.5f)
            {
                target = _center;
            }
            else
            {
                target = _center + _targetSize * normDirection;
            }

            var ratio = MathF.Exp(-_velocity * deltaTime);
            _target = _target * ratio + target * (1 - ratio);
        }
    }
}
