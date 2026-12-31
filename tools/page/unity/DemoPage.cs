using System;
using UnityEngine;

/// <summary>For the build of the demo page alone: one build of Unity for two web pages, so that a visitor of both loads it once. The address of the page says which of the two objects begins, and the other one stays switched off.</summary>
public sealed class DemoPage : MonoBehaviour
{
    [Tooltip("The sample Script games, switched off")]
    public GameObject Games;

    [Tooltip("The sample Event demo, switched off")]
    public GameObject Events;

    void Awake()
    {
        bool isEvents = Application.absoluteURL.IndexOf("/events/", StringComparison.Ordinal) >= 0;
        (isEvents ? Events : Games).SetActive(true);
    }
}
