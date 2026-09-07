// 작성자: 김형진
using UnityEngine;

public class OnNonLoopAnimationEnd : StateMachineBehaviour
{
    override public void OnStateExit(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        //Util.Log("애니메이션 종료");
        animator.GetComponent<EnemyActor>().EndAnimation();
    }
}

