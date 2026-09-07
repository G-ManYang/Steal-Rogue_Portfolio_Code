using System.Collections.Generic;
using UnityEngine;

// 작성자: 김형진

public class EnemyActor : MonoBehaviour
{
    private EnemyController _enemyController;
    private Animator _animator;
    private EnemyState _currentState;
    private RuntimeAnimatorController _animatorController;
    private void Awake()
    {
        _enemyController = GetComponent<EnemyController>();
        _animator = GetComponent<Animator>();
        _animatorController = _animator.runtimeAnimatorController;
    }

    public void SwapAnimationClips(EnemyData enemyData)
    {
        var overrideController = new AnimatorOverrideController(_animatorController);
        var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
        overrideController.GetOverrides(overrides);

        //Util.Log($"오버라이드 슬롯 수: {overrides.Count}");

        for (int i = 0; i < overrides.Count; i++)
        {
            var originalClip = overrides[i].Key;
            string path = $"EnemyAnimationClip/{enemyData.animClipName}/{enemyData.animClipName}_{originalClip.name}";

            var clips = Resources.LoadAll<AnimationClip>(path);
            //Util.Log($"경로: {path} | 찾은 클립 수: {clips.Length}");

            if (clips.Length > 0)
                overrides[i] = new KeyValuePair<AnimationClip, AnimationClip>(originalClip, clips[0]);
        }

        overrideController.ApplyOverrides(overrides);
        _animator.runtimeAnimatorController = overrideController;
    }

    public void SetEnemyState(EnemyState state, float attackMag = 0)
    {
        _currentState = state;
        switch (state)
        {
            case EnemyState.Attack:
                _animator.SetFloat("AttackMag", attackMag);
                _animator.SetInteger("EnemyState", (int)_currentState);
                break;
            default:
                _animator.SetInteger("EnemyState", (int)_currentState);
                break;
        }
    }

    public void EndAnimation()
    {
        SetEnemyState(EnemyState.Idle);
    }
}
