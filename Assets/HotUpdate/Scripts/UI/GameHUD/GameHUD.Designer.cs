using System;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Game
{
	// Generate Id:579edf3c-a383-432f-b02c-baed7629da67
	public partial class GameHUD
	{
		public const string Name = "GameHUD";
		
		[SerializeField]
		public UnityEngine.RectTransform SafeArea;
		[SerializeField]
		public UnityEngine.CanvasGroup Content;
		[SerializeField]
		public UnityEngine.RectTransform ArenaPreview;
		[SerializeField]
		public UnityEngine.UI.Image ArenaBackground;
		[SerializeField]
		public UnityEngine.UI.Image AoeFeedback;
		[SerializeField]
		public UnityEngine.RectTransform HealthRail;
		[SerializeField]
		public UnityEngine.RectTransform HealthClip;
		[SerializeField]
		public UnityEngine.UI.Image HealthFill;
		[SerializeField]
		public TMPro.TextMeshProUGUI HealthText;
		[SerializeField]
		public TMPro.TextMeshProUGUI TimeText;
		[SerializeField]
		public UnityEngine.UI.Button PauseButton;
		[SerializeField]
		public TMPro.TextMeshProUGUI ScoreText;
		[SerializeField]
		public UnityEngine.RectTransform ExperienceCard;
		[SerializeField]
		public TMPro.TextMeshProUGUI LevelText;
		[SerializeField]
		public UnityEngine.RectTransform ExperienceRail;
		[SerializeField]
		public UnityEngine.RectTransform ExperienceClip;
		[SerializeField]
		public UnityEngine.UI.Image ExperienceFill;
		[SerializeField]
		public TMPro.TextMeshProUGUI ExperienceText;
		[SerializeField]
		public UnityEngine.UI.Button SkillButton;
		[SerializeField]
		public UnityEngine.UI.Image SkillCooldownMask;
		[SerializeField]
		public TMPro.TextMeshProUGUI SkillStateText;
		[SerializeField]
		public UnityEngine.RectTransform PauseOverlay;
		[SerializeField]
		public UnityEngine.UI.Button ResumeButton;
		[SerializeField]
		public UnityEngine.UI.Button HomeButton;
		[SerializeField]
		public TMPro.TextMeshProUGUI UpgradeToast;
		
		private GameHUDData mPrivateData = null;
		
		protected override void ClearUIComponents()
		{
			SafeArea = null;
			Content = null;
			ArenaPreview = null;
			ArenaBackground = null;
			AoeFeedback = null;
			HealthRail = null;
			HealthClip = null;
			HealthFill = null;
			HealthText = null;
			TimeText = null;
			PauseButton = null;
			ScoreText = null;
			ExperienceCard = null;
			LevelText = null;
			ExperienceRail = null;
			ExperienceClip = null;
			ExperienceFill = null;
			ExperienceText = null;
			SkillButton = null;
			SkillCooldownMask = null;
			SkillStateText = null;
			PauseOverlay = null;
			ResumeButton = null;
			HomeButton = null;
			UpgradeToast = null;
			
			mData = null;
		}
		
		public GameHUDData Data
		{
			get
			{
				return mData;
			}
		}
		
		GameHUDData mData
		{
			get
			{
				return mPrivateData ?? (mPrivateData = new GameHUDData());
			}
			set
			{
				mUIData = value;
				mPrivateData = value;
			}
		}
	}
}
