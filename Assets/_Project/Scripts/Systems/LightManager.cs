using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public class LightManager : MonoBehaviour
{
    public Light2D globalLight;
    private Coroutine lightOffCoroutine;

    public void TriggerLightOff()
    {
        if (lightOffCoroutine != null)
        {
            StopCoroutine(lightOffCoroutine);
        }

        lightOffCoroutine = StartCoroutine(LightsOffRoutine());
    }

    private IEnumerator LightsOffRoutine()
    {
        globalLight.intensity = 0f;

        yield return new WaitForSeconds(15f);

        globalLight.intensity = 1f;
        lightOffCoroutine = null;
    }
}
