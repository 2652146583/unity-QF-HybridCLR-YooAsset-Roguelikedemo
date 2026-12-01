using YooAsset.Editor;

namespace Launcher.EditorTool
{
    /// <summary>
    /// 让本地构建输出目录与 CDN 路径一一对应：
    /// {构建根}/{平台}/{包裹}/{CDN相对路径}，相对路径由 LaunchConfig.CdnPathTemplate 展开，
    /// 例如 Bundles/StandaloneWindows64/DefaultPackage/UOCCDN/PC/1.0.0。
    /// 上传时把 {平台}/{包裹} 这一层当作 bucket 根，目录结构原样对应，不需要再做映射。
    /// </summary>
    public class PatchBuildParameters : ScriptableBuildParameters
    {
        /// <summary>
        /// CDN 上相对 bucket 根的目录，来自 LaunchConfig.GetCdnFolder()
        /// </summary>
        public string CdnRelativeFolder = string.Empty;

        protected override string GetPackageOutputDirectoryCore()
        {
            return $"{BuildOutputRoot}/{BuildTarget}/{PackageName}/{CdnRelativeFolder}";
        }

        protected override string GetPackageRootDirectoryCore()
        {
            return $"{BuildOutputRoot}/{BuildTarget}/{PackageName}";
        }
    }
}
