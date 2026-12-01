using System;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Game
{
	// Generate Id:b3e8aefc-5bdb-41b3-aff9-65c14e4d7201
	public partial class UpgradePanel
	{
		public const string Name = "UpgradePanel";
		
		[SerializeField]
		public UnityEngine.RectTransform SafeArea;
		[SerializeField]
		public UnityEngine.CanvasGroup Content;
		[SerializeField]
		public UnityEngine.RectTransform Window;
		[SerializeField]
		public TMPro.TextMeshProUGUI TitleText;
		[SerializeField]
		public TMPro.TextMeshProUGUI SubtitleText;
		[SerializeField]
		public UnityEngine.UI.Button Option0;
		[SerializeField]
		public UnityEngine.UI.Image Icon0;
		[SerializeField]
		public TMPro.TextMeshProUGUI Name0;
		[SerializeField]
		public TMPro.TextMeshProUGUI Description0;
		[SerializeField]
		public TMPro.TextMeshProUGUI Stack0;
		[SerializeField]
		public UnityEngine.UI.Button Option1;
		[SerializeField]
		public UnityEngine.UI.Image Icon1;
		[SerializeField]
		public TMPro.TextMeshProUGUI Name1;
		[SerializeField]
		public TMPro.TextMeshProUGUI Description1;
		[SerializeField]
		public TMPro.TextMeshProUGUI Stack1;
		[SerializeField]
		public UnityEngine.UI.Button Option2;
		[SerializeField]
		public UnityEngine.UI.Image Icon2;
		[SerializeField]
		public TMPro.TextMeshProUGUI Name2;
		[SerializeField]
		public TMPro.TextMeshProUGUI Description2;
		[SerializeField]
		public TMPro.TextMeshProUGUI Stack2;
		[SerializeField]
		public TMPro.TextMeshProUGUI HintText;
		
		private UpgradePanelData mPrivateData = null;
		
		protected override void ClearUIComponents()
		{
			SafeArea = null;
			Content = null;
			Window = null;
			TitleText = null;
			SubtitleText = null;
			Option0 = null;
			Icon0 = null;
			Name0 = null;
			Description0 = null;
			Stack0 = null;
			Option1 = null;
			Icon1 = null;
			Name1 = null;
			Description1 = null;
			Stack1 = null;
			Option2 = null;
			Icon2 = null;
			Name2 = null;
			Description2 = null;
			Stack2 = null;
			HintText = null;
			
			mData = null;
		}
		
		public UpgradePanelData Data
		{
			get
			{
				return mData;
			}
		}
		
		UpgradePanelData mData
		{
			get
			{
				return mPrivateData ?? (mPrivateData = new UpgradePanelData());
			}
			set
			{
				mUIData = value;
				mPrivateData = value;
			}
		}
	}
}
