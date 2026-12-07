// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Collections.Generic;

namespace VatsysLogger.Core
{
    /// <summary>The states of a flight data record, in the order vatSys uses.</summary>
    internal enum FdrState
    {
        Null,
        Finished,
        Suspended,
        Inactive,
        Preactive,
        Coordinated,
        Uncontrolled,
        HandoverFirst,
        Controlled,
        Handover,
        Inhibited,
    }

    /// <summary>What the driver reads of a flight data record.</summary>
    internal struct FdrStatus
    {
        public FdrStatus(FdrState state, bool isTrackedByMe, int clearedLower, int clearedUpper, int requestedLevel, string route = null)
        {
            Route = route;
            State = state;
            IsTrackedByMe = isTrackedByMe;
            ClearedLower = clearedLower;
            ClearedUpper = clearedUpper;
            RequestedLevel = requestedLevel;
        }

        public FdrState State { get; }

        /// <summary>The local controller tracks the aircraft.</summary>
        public bool IsTrackedByMe { get; }

        /// <summary>The lower cleared level as vatSys stores it, or <see cref="ClearedLevel.None"/>.</summary>
        public int ClearedLower { get; }

        /// <summary>The cleared level, or the upper one of a block, as vatSys stores it, or <see cref="ClearedLevel.None"/>.</summary>
        public int ClearedUpper { get; }

        /// <summary>The requested level as vatSys stores it.</summary>
        public int RequestedLevel { get; }

        /// <summary>The route as vatSys stores it, or null when it has none.</summary>
        public string Route { get; }

        /// <summary>The flight is active: COORDINATED or beyond.</summary>
        public bool IsActive => State >= FdrState.Coordinated;

        /// <summary>CONTROLLED and tracked by me.</summary>
        public bool IsControlledByMe => State == FdrState.Controlled && IsTrackedByMe;
    }

    /// <summary>The flight data records of vatSys, as the driver reads and changes them.</summary>
    internal interface IFdrControl
    {
        /// <summary>The record of <paramref name="aircraft"/> now, or null when vatSys has none.</summary>
        FdrStatus? Read(string aircraft);

        /// <summary>Estimates the flight: from below COORDINATED it becomes COORDINATED.</summary>
        void Estimate(string aircraft);

        /// <summary>Hands off first: from COORDINATED it becomes HANDOVER_FIRST.</summary>
        void HandOffFirst(string aircraft);

        /// <summary>
        /// Accepts jurisdiction: from UNCONTROLLED, HANDOVER, HANDOVER_FIRST or CONTROLLED by
        /// someone else it becomes CONTROLLED by me. vatSys first takes an INHIBITED record back to the state it had
        /// before, so from there it may take more steps.
        /// </summary>
        void Accept(string aircraft);

        /// <summary>Hands off to none: an aircraft of mine is no longer tracked by me.</summary>
        void Release(string aircraft);

        /// <summary>
        /// Hands jurisdiction of an aircraft of mine to <paramref name="controller"/>: it becomes
        /// HANDOVER. Does nothing while vatSys does not know that controller.
        /// </summary>
        void HandOff(string aircraft, string controller);

        /// <summary>Sets the cleared level, the levels exactly as given.</summary>
        void SetClearedLevel(string aircraft, ClearedLevel level);

        /// <summary>Sets the route; vatSys keeps the times of the points the old route shares from its start.</summary>
        void SetRoute(string aircraft, string route);

        /// <summary>Sets the requested level, the number exactly as given.</summary>
        void SetRequestedLevel(string aircraft, int level);
    }

    /// <summary>
    /// One call a repeated operation makes on a record. The calls of one operation come in
    /// <see cref="Order"/>: when the call a record needs comes after the last one made, the last
    /// one has shown its effect.
    /// </summary>
    internal sealed class FdrStep
    {
        private readonly Action<IFdrControl, string> _call;

        public FdrStep(int order, Action<IFdrControl, string> call)
        {
            Order = order;
            _call = call;
        }

        public int Order { get; }

        public void Perform(IFdrControl fdrs, string aircraft)
        {
            _call(fdrs, aircraft);
        }
    }

    /// <summary>
    /// Performs the repeated operations one step at a time. Each tick it reads the record, does
    /// the one step the operation needs and waits for the step's effect before the next. An
    /// operation is done once its goal (<see cref="RepeatedOperation.IsGoal"/>) has held for
    /// <see cref="SettleTime"/>, so a state that falls back (vatSys processing its own late
    /// estimate) is brought forward again; a goal met before any step means nothing is done. A
    /// step whose effect has not shown is done again after <see cref="StepWait"/>. An operation
    /// whose aircraft has no record yet, or whose read fails, waits and reads again next tick.
    /// It is dropped <see cref="OperationTimeout"/> after it starts, at once when a step throws,
    /// and at once when the record is NULL, FINISHED or SUSPENDED: estimating would activate a
    /// flight that has ended. Operations for one aircraft run in the order added; aircraft do not
    /// wait for each other. Every operation added comes out of <see cref="TakeFinished"/> once,
    /// when it is done, dropped, superseded or cleared. Time is passed in. Not thread-safe: the
    /// caller serialises calls.
    /// </summary>
    internal sealed class RepeatedOperationDriver
    {
        /// <summary>How long an operation may take from when it starts.</summary>
        public static readonly TimeSpan OperationTimeout = TimeSpan.FromSeconds(30);

        /// <summary>How long a step may take to show its effect before it is done again.</summary>
        public static readonly TimeSpan StepWait = TimeSpan.FromSeconds(2);

        /// <summary>How long the goal must hold after a step before the operation is done.</summary>
        public static readonly TimeSpan SettleTime = TimeSpan.FromSeconds(2);

        private readonly IFdrControl _fdrs;
        private readonly List<string> _aircraft = new List<string>();
        private readonly Dictionary<string, Queue<Run>> _queues = new Dictionary<string, Queue<Run>>(StringComparer.OrdinalIgnoreCase);
        private readonly List<RepeatedOperation> _finished = new List<RepeatedOperation>();

        public RepeatedOperationDriver(IFdrControl fdrs)
        {
            _fdrs = fdrs;
        }

        /// <summary>
        /// Queues the operations that became due together (one take from the playback, in
        /// recorded order). An operation that a later driven one of the same aircraft in the
        /// batch supersedes (<see cref="RepeatedOperation.IsSupersededBy"/>) is not driven and is
        /// finished at once, so the batch leaves each aircraft as the recording does at its end.
        /// </summary>
        public void Add(IReadOnlyList<RepeatedOperation> dueTogether)
        {
            var superseded = Superseded(dueTogether);
            for (var i = 0; i < dueTogether.Count; i++)
            {
                if (superseded[i])
                {
                    _finished.Add(dueTogether[i]);
                }
                else
                {
                    Queue(dueTogether[i]);
                }
            }
        }

        /// <summary>
        /// Which operations of a batch a later driven one supersedes, decided from the last
        /// backwards so that a superseded operation supersedes nothing.
        /// </summary>
        private static bool[] Superseded(IReadOnlyList<RepeatedOperation> operations)
        {
            var superseded = new bool[operations.Count];
            for (var i = operations.Count - 1; i >= 0; i--)
            {
                for (var later = i + 1; later < operations.Count && !superseded[i]; later++)
                {
                    superseded[i] = !superseded[later]
                        && operations[i].IsSameAircraft(operations[later])
                        && operations[i].IsSupersededBy(operations[later]);
                }
            }

            return superseded;
        }

        private void Queue(RepeatedOperation operation)
        {
            if (!_queues.TryGetValue(operation.Aircraft, out var queue))
            {
                queue = new Queue<Run>();
                _queues.Add(operation.Aircraft, queue);
                _aircraft.Add(operation.Aircraft);
            }

            queue.Enqueue(new Run(operation));
        }

        /// <summary>Moves every aircraft's first operation on; one that ends lets the next one start at once.</summary>
        public void Tick(TimeSpan now)
        {
            foreach (var aircraft in _aircraft.ToArray())
            {
                var queue = _queues[aircraft];
                while (queue.Count > 0 && IsOver(queue.Peek(), now))
                {
                    _finished.Add(queue.Dequeue().Operation);
                }

                if (queue.Count == 0)
                {
                    _queues.Remove(aircraft);
                    _aircraft.Remove(aircraft);
                }
            }
        }

        /// <summary>Drops every pending operation; they are finished.</summary>
        public void Clear()
        {
            foreach (var aircraft in _aircraft)
            {
                foreach (var run in _queues[aircraft])
                {
                    _finished.Add(run.Operation);
                }
            }

            _queues.Clear();
            _aircraft.Clear();
        }

        /// <summary>The operations finished since the last call: done, dropped, superseded or cleared.</summary>
        public IReadOnlyList<RepeatedOperation> TakeFinished()
        {
            var finished = _finished.ToArray();
            _finished.Clear();
            return finished;
        }

        /// <summary>Moves one operation on; true when it is done, timed out, failed or cannot be done.</summary>
        private bool IsOver(Run run, TimeSpan now)
        {
            run.Started = run.Started ?? now;
            if (now - run.Started.Value >= OperationTimeout)
            {
                return true;
            }

            var operation = run.Operation;
            FdrStatus? read;
            try
            {
                read = _fdrs.Read(operation.Aircraft);
            }
            catch (Exception)
            {
                // No answer this tick; read again on the next.
                return false;
            }

            if (read == null)
            {
                return false;
            }

            var status = read.Value;
            if (status.State < FdrState.Inactive)
            {
                return true;
            }

            if (operation.IsGoal(status))
            {
                if (run.LastStep == null)
                {
                    return true;
                }

                run.GoalSince = run.GoalSince ?? now;
                return now - run.GoalSince.Value >= SettleTime;
            }

            run.GoalSince = null;
            var step = operation.NextStep(status);
            if (step == null)
            {
                return false;
            }

            if (run.LastStep != null && step.Order <= run.LastStep.Order && now - run.LastStepAt < StepWait)
            {
                return false;
            }

            run.LastStep = step;
            run.LastStepAt = now;
            try
            {
                step.Perform(_fdrs, operation.Aircraft);
                return false;
            }
            catch (Exception)
            {
                return true;
            }
        }

        private sealed class Run
        {
            public Run(RepeatedOperation operation)
            {
                Operation = operation;
            }

            public RepeatedOperation Operation { get; }

            public TimeSpan? Started { get; set; }

            public FdrStep LastStep { get; set; }

            public TimeSpan LastStepAt { get; set; }

            /// <summary>Since when the goal has held after a step.</summary>
            public TimeSpan? GoalSince { get; set; }
        }
    }
}
