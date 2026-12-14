using System;
using UnityEngine;
using UnityEngine.Events;

namespace TW.Character.Core
{
	public class ControllerColliderHitListener : MonoBehaviour
	{
		[Serializable]
		public class ControllerColliderHitEvent : UnityEvent<ControllerColliderHit> { }

		public ControllerColliderHitEvent onColliderHit;
		public ControllerColliderHitEvent onReceivedHit;


		//public event Action<ControllerColliderHit> onHit;

		private void OnControllerColliderHit(ControllerColliderHit hit)
		{
			onColliderHit.Invoke(hit);
		}

		public void ReceiveHit(ControllerColliderHit hit)
		{
			onReceivedHit.Invoke(hit);

		}

	}
}