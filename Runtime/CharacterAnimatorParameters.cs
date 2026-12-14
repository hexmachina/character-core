using TW.Attributes;
using UnityEngine;

namespace TW.Character.Core
{

	[CreateAssetMenu(menuName = "Data/Animator/Character Parameters")]
	public class CharacterAnimatorParameters : ScriptableObject
	{
#if UNITY_EDITOR
		[SerializeField] private RuntimeAnimatorController controller;
#endif
		[Space]
		[AnimatorParameter]
		public int InputHorizontal;
		[AnimatorParameter]
		public int InputVertical;
		[AnimatorParameter]
		public int InputMagnitude;
		[AnimatorParameter]
		public int IsGrounded;
		[AnimatorParameter]
		public int IsStrafing;
		[AnimatorParameter]
		public int IsSprinting;
		[AnimatorParameter]
		public int GroundDistance;
		[AnimatorParameter]
		public int IsCrouching;
	}
}