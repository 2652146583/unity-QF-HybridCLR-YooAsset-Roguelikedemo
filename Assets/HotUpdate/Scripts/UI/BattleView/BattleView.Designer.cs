using System;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Game
{
	// Generate Id:b872d0fe-0fb5-4cfa-b765-2847a372e439
	public partial class BattleView
	{
		public const string Name = "BattleView";
		
		[SerializeField]
		public UnityEngine.UI.Image Background;
		[SerializeField]
		public UnityEngine.RectTransform SafeArea;
		[SerializeField]
		public UnityEngine.RectTransform Content;
		[SerializeField]
		public UnityEngine.RectTransform Actors;
		[SerializeField]
		public UnityEngine.UI.Image BaseImage;
		[SerializeField]
		public UnityEngine.UI.Image MountImage;
		[SerializeField]
		public UnityEngine.UI.Image TurretImage;
		[SerializeField]
		public UnityEngine.RectTransform Projectiles;
		[SerializeField]
		public UnityEngine.RectTransform Effects;
		[SerializeField]
		public HotUpdate.VFX.SkillFeedbackPlayer SkillFeedback;
		
		private BattleViewData mPrivateData = null;
		
		protected override void ClearUIComponents()
		{
			Background = null;
			SafeArea = null;
			Content = null;
			Actors = null;
			BaseImage = null;
			MountImage = null;
			TurretImage = null;
			Projectiles = null;
			Effects = null;
			SkillFeedback = null;
			
			mData = null;
		}
		
		public BattleViewData Data
		{
			get
			{
				return mData;
			}
		}
		
		BattleViewData mData
		{
			get
			{
				return mPrivateData ?? (mPrivateData = new BattleViewData());
			}
			set
			{
				mUIData = value;
				mPrivateData = value;
			}
		}
	}
}
