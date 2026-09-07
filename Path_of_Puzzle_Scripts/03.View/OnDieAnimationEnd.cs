// 작성자: 김형진

using UnityEngine;

public class OnDieAnimationEnd : StateMachineBehaviour
{
    override public void OnStateExit(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        Util.Log("죽음 애니메이션 종료");
        animator.gameObject.GetComponent<EnemyController>().EnemyDead();
    }
}

