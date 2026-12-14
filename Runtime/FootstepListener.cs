using UnityEngine;
using UnityEngine.Events;

namespace TW.Character.Core
{
	public class FootstepListener : MonoBehaviour
	{
		[SerializeField] private Transform leftFoot;
		[SerializeField] private Transform rightFoot;
		public UnityEvent<Transform> onFootstep = new();
		public void LeftFootContact(AnimationEvent animationEvent)
		{
			if (animationEvent.animatorClipInfo.weight < 0.1f || !leftFoot)
				return;

			onFootstep.Invoke(leftFoot);
		}

		public void RightFootContact(AnimationEvent animationEvent)
		{
			if (animationEvent.animatorClipInfo.weight < 0.1f || !rightFoot)
				return;


			onFootstep.Invoke(rightFoot);

		}
	}

}
