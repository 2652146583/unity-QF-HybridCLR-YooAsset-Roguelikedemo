using UnityEngine;
using UnityEngine.UI;

namespace HotUpdate.VFX
{
    /// <summary>用顶点 UV0 的 zw 传进度/阶段/强度，共享材质，不逐帧创建材质实例。</summary>
    public sealed class SkillStampGraphic : MaskableGraphic
    {
        /// <summary>
        /// _progress：归一化动画进度，写入 UV0.z。
        /// _stage：图形阶段编号，写入 UV0.w 的整数部分。
        /// _intensity：效果强度，以十分之一倍打包到 UV0.w，与阶段一并传给 Shader。
        /// </summary>
        private float _progress, _stage, _intensity = 1;
        /// <summary>约束进度和强度并标记顶点需重建，将动画参数通过顶点传给共享 Shader。</summary>
        /// <param name="progress">归一化动画进度，范围为 0～1。</param>
        /// <param name="stage">Shader 图形分支编号：0 提示、1 印章、2 命中、3 冲击波、4 碎纸、5 落印、6 放射线。</param>
        /// <param name="intensity">效果强度，最终限制在 0～2。</param>
        public void SetFrame(float progress, int stage, float intensity)
        {
            _progress = Mathf.Clamp01(progress); _stage = stage; _intensity = Mathf.Clamp(intensity, 0, 2);
            SetVerticesDirty();
        }
        /// <summary>构建覆盖自身矩形的四顶点双三角形网格。</summary>
        /// <param name="mesh">Unity UI 提供的顶点与三角形写入器。</param>
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear(); var r = rectTransform.rect; var vertex = UIVertex.simpleVert; vertex.color = color;
            Add(mesh, vertex, r.xMin, r.yMin, 0, 0); Add(mesh, vertex, r.xMin, r.yMax, 0, 1);
            Add(mesh, vertex, r.xMax, r.yMax, 1, 1); Add(mesh, vertex, r.xMax, r.yMin, 1, 0);
            mesh.AddTriangle(0, 1, 2); mesh.AddTriangle(2, 3, 0);
        }
        /// <summary>写入单个顶点：UV0.xy 为局部坐标，z 为进度，w 打包阶段与十分之一强度。</summary>
        /// <param name="mesh">Unity UI 提供的顶点与三角形写入器。</param>
        /// <param name="vertex">携带颜色等基础数据的 UI 顶点。</param>
        /// <param name="x">顶点局部横坐标。</param>
        /// <param name="y">顶点局部纵坐标。</param>
        /// <param name="u">顶点基础纹理横坐标。</param>
        /// <param name="v">顶点基础纹理纵坐标。</param>
        private void Add(VertexHelper mesh, UIVertex vertex, float x, float y, float u, float v)
        {
            vertex.position = new Vector3(x, y, 0);
            vertex.uv0 = new Vector4(u, v, _progress, _stage + _intensity * .1f);
            mesh.AddVert(vertex);
        }
    }
}
