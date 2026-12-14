using UnityEngine;

namespace TW.Character.Core
{

	[CreateAssetMenu(menuName = "Data/Modifier/Character Controller")]
	public class CharacterControllerModifier : ScriptableObject
	{
		public Vector3 center;
		public float height;

		public void Modify(CharacterController character)
		{
			character.center = center;
			character.height = height;
		}
	}
}

