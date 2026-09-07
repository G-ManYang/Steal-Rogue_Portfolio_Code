using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

//작성자: 김형진
public class StateMachine : MonoBehaviour
{
    public IState CurrentState { get; private set; }

    public event Action<IState, IState> OnStateChanged;

    public void Initialize(IState startState)
    {
        CurrentState = startState;
        CurrentState.Enter();
    }

    public void ChangeState(IState newState)
    {
        if (CurrentState == newState) return;

        IState prevState = CurrentState;
        CurrentState?.Exit();
        CurrentState = newState;
        CurrentState.Enter();

        OnStateChanged?.Invoke(prevState, CurrentState);
    }

    public void Update()
    {
        CurrentState?.Execute();
    }
}
