using CloudBeat.Game;
using UnityEngine;

namespace RadioArchipelago.World
{
    // Each syllable of the lead's three-note pickup opens another petal.
    public sealed class FirebloomReceiver : MonoBehaviour
    {
        public Transform[] petals;
        private IslandRun player;

        internal void Bind(IslandRun owner) => player = owner;

        private void LateUpdate()
        {
            if (player == null || player.Map == null) return;
            float seconds = (float)(player.GameTime - player.Map.delayTime);
            // Fira Taka. The opening chord is followed by 4 bars of upbeat strums.
            float beats = Mathf.Max(0, (seconds - .020f) * (132f / 60f));
            bool chorus = beats>=16 && beats<32 || beats>=96 && beats<112 || beats>=176;
            for (int i = 0; i < petals.Length; i++)
            {
                float phase = Mathf.Repeat(beats - i * .5f, 4);
                float rise = Mathf.SmoothStep(0,1,phase/.53f);
                float fall = Mathf.SmoothStep(0,1,(phase-2.5f)/1.5f);
                float opening = (rise - fall) * (chorus ? 1f : .45f);
                if (seconds > 87.30f) opening = 1;
                float angle = (i-1)*Mathf.Lerp(29,66,opening);
                petals[i].localRotation = Quaternion.Euler(-8-opening*12,0,angle);
                petals[i].localScale = new Vector3(.82f+.18f*opening,.89f+.15f*opening,1);
            }
        }
    }
}
