using System;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Game
{
	// Generate Id:eaddc9c8-8662-4f53-b8a6-b603d24238f4
	public partial class GameEndPanel
	{
		public const string Name = "GameEndPanel";
		
		[SerializeField]
		public UnityEngine.UI.Image Backdrop;
		[SerializeField]
		public UnityEngine.RectTransform SafeArea;
		[SerializeField]
		public UnityEngine.CanvasGroup Content;
		[SerializeField]
		public UnityEngine.RectTransform ResultCard;
		[SerializeField]
		public TMPro.TextMeshProUGUI TitleText;
		[SerializeField]
		public UnityEngine.UI.Image ResultIcon;
		[SerializeField]
		public TMPro.TextMeshProUGUI SubtitleText;
		[SerializeField]
		public TMPro.TextMeshProUGUI ScoreText;
		[SerializeField]
		public UnityEngine.RectTransform NewRecord;
		[SerializeField]
		public TMPro.TextMeshProUGUI BestScoreText;
		[SerializeField]
		public TMPro.TextMeshProUGUI SurvivedText;
		[SerializeField]
		public UnityEngine.UI.Button RetryButton;
		[SerializeField]
		public TMPro.TextMeshProUGUI RetryLabel;
		[SerializeField]
		public UnityEngine.UI.Button HomeButton;
		
		private GameEndPanelData mPrivateData = null;
		
		protected override void ClearUIComponents()
		{
			Backdrop = null;
			SafeArea = null;
			Content = null;
			ResultCard = null;
			TitleText = null;
			ResultIcon = null;
			SubtitleText = null;
			ScoreText = null;
			NewRecord = null;
			BestScoreText = null;
			SurvivedText = null;
			RetryButton = null;
			RetryLabel = null;
			HomeButton = null;
			
			mData = null;
		}
		
		public GameEndPanelData Data
		{
			get
			{
				return mData;
			}
		}
		
		GameEndPanelData mData
		{
			get
			{
				return mPrivateData ?? (mPrivateData = new GameEndPanelData());
			}
			set
			{
				mUIData = value;
				mPrivateData = value;
			}
		}
	}
}
