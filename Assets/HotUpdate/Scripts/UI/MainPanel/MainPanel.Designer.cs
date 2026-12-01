using System;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Game
{
	// Generate Id:251c987f-1d2d-48cb-bbb2-f54c11cf2a98
	public partial class MainPanel
	{
		public const string Name = "MainPanel";
		
		[SerializeField]
		public UnityEngine.UI.Image Background;
		[SerializeField]
		public UnityEngine.RectTransform SafeArea;
		[SerializeField]
		public UnityEngine.CanvasGroup Content;
		[SerializeField]
		public UnityEngine.RectTransform TitleLogo;
		[SerializeField]
		public UnityEngine.UI.Button StartButton;
		[SerializeField]
		public UnityEngine.UI.Button MusicToggle;
		[SerializeField]
		public TMPro.TextMeshProUGUI MusicLabel;
		[SerializeField]
		public UnityEngine.UI.Button SoundToggle;
		[SerializeField]
		public TMPro.TextMeshProUGUI SoundLabel;
		
		private MainPanelData mPrivateData = null;
		
		protected override void ClearUIComponents()
		{
			Background = null;
			SafeArea = null;
			Content = null;
			TitleLogo = null;
			StartButton = null;
			MusicToggle = null;
			MusicLabel = null;
			SoundToggle = null;
			SoundLabel = null;
			
			mData = null;
		}
		
		public MainPanelData Data
		{
			get
			{
				return mData;
			}
		}
		
		MainPanelData mData
		{
			get
			{
				return mPrivateData ?? (mPrivateData = new MainPanelData());
			}
			set
			{
				mUIData = value;
				mPrivateData = value;
			}
		}
	}
}
