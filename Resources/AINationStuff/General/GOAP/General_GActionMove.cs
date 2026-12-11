using UnityEngine.AI;

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
[CreateAssetMenu(menuName = "GeneralAI/Move")]
public class General_GActionMove : General_GAction
{
    public override bool IsAchievable() 
    {
        running = true;
        return true;
    }
    public override float GrabCost()
    {
        return 0f;
    }
    public override bool Execute()
    {
        // Owners advances the transform every physics tick. This action only waits for
        // that movement to reach its destination, keeping AI planning on campaign ticks.
        if(generalBrainy.army.IsTargetNull())
        {
            running = false;
            //Debug.LogError("Arrived!");
            return true;
        }
        return false;
    }
}
