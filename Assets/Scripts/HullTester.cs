using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Common;
using Unity.Collections;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityNativeHull;
using Debug = UnityEngine.Debug;

/// <summary>
/// 测试类
/// </summary>
[ExecuteInEditMode] // 在编辑模式下执行
public class HullTester : MonoBehaviour
{
    public List<Transform> Transforms;  // 要测试的节点列表
    
    public DebugHullFlags HullDrawingOptions = DebugHullFlags.Outline;  // 凸包绘制选项
    
    [Header("可视化选项")]
    public bool DrawIsCollided;  // 绘制碰撞状态
    public bool DrawIntersection; // 绘制相交区域（暂时没用到）

    [Header("控制台日志")]
    public bool LogContact;       // 记录接触日志（暂时没用到）

    private Dictionary<int, TestShape> Hulls;  // 凸包字典(键:实例ID, 值:TestShape测试形状)
    
    
    void Update()
    {
        HandleTransformChanged();  // 处理Transform列表的变化（新增/删除物体等）
        HandleHullCollisions();    // 处理凸包之间的碰撞检测
    }
    
    // 处理变换变化
    // 即每帧调用，得到所有Transfrom组件
    // 去重后在字典里查询，如果字典里没有，则重新根据所有Transfrom组件构成字典
    // 如果字典里都有，则函数退出
    // 这不是判断物体平移的函数
    // 这只是去检测有多少凸面体参与碰撞
    private void HandleTransformChanged()
    {
        //Transforms.ToList()为了得到副本不影响原来的，Distinct去除列表中的重复元素，然后只保留激活状态的节点，最后输出一个List出来
        //这里主要是为了测试方便，也就不写什么缓存来减少GC了
        var transforms = Transforms.ToList().Distinct().Where(t => t.gameObject.activeSelf).ToList();
        var newTransformFound = false;  
        var transformCount = 0; // 有效Transform的数量
        
        //过滤下有没有新的物体，看看要不要重建
        if (Hulls != null)
        {
            for (var i = 0; i < transforms.Count; i++)
            {
                var t = transforms[i];
                // 跳过空引用（物体被删除但未从列表移除的情况）
                if (t == null)  
                    continue;

                // 统计有效Transform的数量
                transformCount++;

                // 如果在 Inspector 面板，新拖拽一个游戏对象（之前不在列表中），跳出该循环
                var foundNewHull = !Hulls.ContainsKey(t.GetInstanceID());
                if (foundNewHull)
                {
                    newTransformFound = true;
                    break;
                }
            }

            // 如果没有新物体且数量不变，无需重建，直接返回
            if (!newTransformFound && transformCount == Hulls.Count)
                return;
        }

        //经历过上面的判断还能到这里就是要重建凸包了
        Debug.Log("重建对象");

        //安全释放已有的凸包资源
        EnsureDestroyed();

        // ---------关键------------
        // ------------------------
        // ------------------------
        // ------------------------
        // 保存下不为空的节点，InstanceID作为key，创建的TestShape作为value记录在字典里，方便后续使用
        Hulls = transforms.Where(t => t != null).ToDictionary(k => k.GetInstanceID(), CreateShape);
        
        //Unity编辑器中的一个方法，强制重新绘制场景视图
        SceneView.RepaintAll();
    }
    
    // 创建测试形状
    private TestShape CreateShape(Transform t)
    {        
        var hull = CreateHull(t);
        
        return new TestShape
        {
            Id = t.GetInstanceID(),
            Hull = hull,
        };
    }
    
    // 根据变换创建凸包
    private NativeHull CreateHull(Transform v)
    {
        // 尝试从MeshCollider获取网格创建凸包 （碰撞网格：与凸包形状一致）
        var collider = v.GetComponent<Collider>();
        if(collider is MeshCollider meshCollider)
        { 
            return HullFactory.CreateFromMesh(meshCollider.sharedMesh);  // 从网格碰撞体创建凸包
        }
        
        // 如果没有MeshCollider，尝试从MeshFilter获取网格创建凸包 （渲染网格：虽然外观大致一样，但比碰撞网格复杂）
        var mf = v.GetComponent<MeshFilter>();
        if(mf != null && mf.sharedMesh != null)
        { 
            return HullFactory.CreateFromMesh(mf.sharedMesh);  // 从网格过滤器创建凸包
        }
        
        // 如果都无法获取网格，抛出异常
        throw new InvalidOperationException($"无法从游戏对象 '{v?.name}' 创建凸包");
    }
    
    // 处理凸包的绘制和之间的碰撞检测
    private void HandleHullCollisions()
    {
        for (int i = 0; i < Transforms.Count; ++i)
        {
            var tA = Transforms[i];
            if (tA == null)
                continue;

            // 获取A物体的凸包和节点信息
            var hullA = Hulls[tA.GetInstanceID()].Hull;
            //RigidTransform是Unity.Mathematics下的高性能结构体，就是为了之后的变换速度快，只关心位置角度这些信息
            var transformA = new RigidTransform(tA.rotation, tA.position);

            // 绘制A物体的凸包调试信息，主要就是外部轮廓（根据HullDrawingOptions设置）
            HullDrawingUtility.DrawDebugHull(hullA, transformA, HullDrawingOptions);
            
            // 与其他物体（作为B物体）的碰撞检测
            for (int j = i + 1; j < Transforms.Count; j++)
            {
                var tB = Transforms[j];
                if (tB == null)
                    continue;

                // 如果两个物体都没有变化（位置、旋转或缩放），跳过碰撞检测（优化性能）
                if (!tA.hasChanged && !tB.hasChanged)
                    continue;
                
                // 获取B物体的凸包和变换信息
                var hullB = Hulls[tB.GetInstanceID()].Hull;
                var transformB = new RigidTransform(tB.rotation, tB.position);

                // ---------关键------------
                // ------------------------
                // ------------------------
                // ------------------------
                // 绘制A和B物体的碰撞信息
                DrawHullCollision(transformA, hullA, transformB, hullB);
            }
        }
    }
    
    // 绘制两个凸包的碰撞信息（如果发生碰撞）
    public void DrawHullCollision(RigidTransform t1, NativeHull hull1, RigidTransform t2, NativeHull hull2)
    {
        // 获取碰撞检测信息（是否碰撞、碰撞点等）
        var collision = HullCollision.GetDebugCollisionInfo(t1, hull1, t2, hull2);
        // 如果发生碰撞
        if (collision.IsColliding)  
        {
            
            // 如果启用了绘制碰撞状态，在两个物体位置绘制蓝色小球标记
            if(DrawIsCollided)
            {
                DebugDrawer.DrawSphere(t1.pos, 0.1f, UnityColors.GhostDodgerBlue);
                DebugDrawer.DrawSphere(t2.pos, 0.1f, UnityColors.GhostDodgerBlue);
            }
        }
    }
    
    void OnDestroy() => EnsureDestroyed();
    void OnDisable() => EnsureDestroyed();

    // 确保资源被销毁
    private void EnsureDestroyed()
    {
        if (Hulls == null)
            return;

        foreach(var kvp in Hulls)
        {
            if (kvp.Value.Hull.IsValid)
            {
                kvp.Value.Hull.Dispose();
            }
        }
 
        Hulls.Clear();
    }
}