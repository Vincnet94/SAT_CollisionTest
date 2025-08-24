using System.Diagnostics;
using Unity.Mathematics;
using UnityEngine;
using static Unity.Mathematics.math;

namespace UnityNativeHull
{
    // 相当于潜在的分离面
    // NativePlane 结构体用于表示一个平面
    [DebuggerDisplay("NativePlane: {Normal}, {Offset}")]
    public unsafe struct NativePlane
    {
        /// <summary>
        /// 平面的法向量，表示平面相对于 hull 原点的方向。即潜在的分离轴
        /// </summary>
        public float3 Normal;

        /// <summary>
        /// 平面到 hull 原点的距离。
        /// </summary>
        public float Offset;

        // 构造函数，初始化平面的法向量和偏移量
        public NativePlane(float3 normal, float offset)
        {
            Normal = normal;
            Offset = offset;    
        }

        // 计算某一点到平面的距离
        public float Distance(float3 point)
        {
            // 平面方程可以表示为 Normal ⋅ P = Offset
            // Normal 是平面的法向量（归一化）
            // P 是平面上的任意一点。
            // Offset 是从原点（0, 0, 0）到平面的距离，沿着法线方向的距离。
            
            // 设平面上一点x，那么根据平面方程 Normal · (X - P) = 0 ，因为垂直
            // 即 Normal · X = Normal · P ，令 Normal · X = Offset
            // 那么 Normal · X = Offset，
            // 可得 平面上任一点 与 法向量 的点积等于 Offset, 相当于 d
            
            // 现在求Distance，假设 P 是平面外的一点，它到平面的垂直距离就是Distance，记为d
            // 从 P 向平面作垂线，垂足为 P'（P' 在平面上），则 PP' 的长度就是所求距离
            // P'P = d · Normal = OP - OP‘ => P - P', O为原点
            // 即 P' = P - d · Normal
            
            // Normal · P' = Offset => Normal · （P - d · Normal） = Offset
            // Normal · P - d = Offset
            // d = Normal · P - Offset
            return dot(Normal, point) - Offset;
        }

        // 计算某一点到平面的最近点
        public float3 ClosestPoint(float3 point)
        {
            return point - Distance(point) * normalize(Normal);
        }

        // 通过刚体变换来转换平面
        public static NativePlane operator *(RigidTransform t, NativePlane plane)
        {
            // 对平面的法向量进行旋转变换
            // 平面的法向量必须始终垂直于平面表面。当平面发生旋转时，法向量的方向也必须同步旋转
            float3 normal = mul(t.rot, plane.Normal);
            
            // 返回平面的位置和法向量经过刚体变换后的平面,新的偏移量 = 旧的偏移量 + 新法向量与刚体平移部分的点积
            // 原方程 dot(plane.Normal, x) = plane.Offset
            // x = x' - t.pos
            // dot(plane.Normal, x' - t.pos) = plane.Offset => dot(plane.Normal, x') - dot(plane.Normal, t.pos) = plane.Offset
            // 即 dot(plane.Normal, x') = plane.Offset + dot(plane.Normal, t.pos)
            return new NativePlane(normal, plane.Offset + dot(normal, t.pos));
        }
    };
}