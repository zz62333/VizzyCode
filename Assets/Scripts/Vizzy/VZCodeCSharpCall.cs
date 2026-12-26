namespace Assets.Scripts.Vizzy
{
    using System;
    using ModApi.Craft.Program;
    using ModApi.Craft.Program.Expressions;
    using ModApi.Craft.Program.Instructions;

    /// <summary>
    /// A square Vizzy instruction with one empty expression slot. Drop the round C#
    /// expression (class) you want into the slot; the instruction runs it and then
    /// continues with the next instruction.
    /// </summary>
    [Serializable]
    public class VZCodeCSharpCall : ProgramInstruction
    {
        public VZCodeCSharpCall()
        {
            Style = VizzyBlockRegistration.CSharpCallStyleId;
            InitializeExpressions(new ProgramExpression[]
            {
                new ConstantExpression(string.Empty)
            });
        }

        public override ProgramInstruction Execute(IThreadContext context)
        {
            // Drop any wait request left over from an expression evaluated outside this
            // block (for example a C# expression used in a native WaitUntil condition).
            Vz.ConsumeWaitRequest(context);

            if (Expressions.Count > 0)
            {
                ProgramExpression expression = Expressions[0];
                try
                {
                    ExpressionResult result = expression.Evaluate(context);

                    // A CallCustomExpression already runs its target. A text constant is
                    // treated as a target block name so the slot can also be filled by
                    // typing/dragging text.
                    if (!(expression is CallCustomExpression) && result != null)
                    {
                        string targetName = result.TextValue;
                        if (!string.IsNullOrEmpty(targetName))
                        {
                            CustomExpression target = context.GetCustomExpression(targetName);
                            if (target != null)
                            {
                                target.Evaluate(context);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    if (Vz.IsWaitException(ex))
                    {
                        context.BreakExecution(BreakExecutionType.Wait);
                        return this;
                    }

                    RuntimeErrors.Report(ex, nameof(VZCodeCSharpCall));
                    if (context.Log != null)
                    {
                        context.Log.LogError(
                            "C# call block failed: " + ex.Message,
                            context,
                            this);
                    }
                }
            }

            // Vz.WaitUntil returns false for a condition that is not met yet: keep this
            // instruction as the next one and stop the thread for this frame, exactly like
            // the game's "wait until" block. The expression is evaluated again next frame.
            if (Vz.ConsumeWaitRequest(context))
            {
                context.BreakExecution(BreakExecutionType.Wait);
                return this;
            }

            return Next;
        }
    }
}
