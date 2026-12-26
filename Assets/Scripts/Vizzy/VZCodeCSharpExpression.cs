namespace Assets.Scripts.Vizzy
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Reflection;
    using ModApi.Craft.Program;
    using ModApi.Craft.Program.Expressions;

    /// <summary>
    /// A custom expression definition that follows the game's CustomExpression model:
    /// it is stored in FlightProgram.CustomExpressions, appears as a definition block on
    /// the canvas, and is callable through the normal CallCustomExpression blocks in the
    /// Custom Expressions toolbox category (and our own category).
    /// </summary>
    [Serializable]
    public class VZCodeCSharpExpression : CustomExpression
    {
        /// <summary>
        /// The C# code entered in the definition window.
        /// </summary>
        [ProgramNodeProperty]
        private string _code = string.Empty;

        /// <summary>
        /// Used to log a compile/runtime failure only once per definition instance.
        /// </summary>
        [NonSerialized]
        private bool _errorLogged;

        /// <summary>
        /// Active coroutine (iterator entry point). Kept between evaluations so a
        /// <c>yield return</c> resumes exactly where it stopped instead of re-running the
        /// whole method.
        /// </summary>
        [NonSerialized]
        private IEnumerator _coroutine;

        /// <summary>Remaining seconds to wait after a non-zero <c>yield return</c>.</summary>
        [NonSerialized]
        private double _coroutineWait;

        /// <summary>
        /// Active async/await entry point. The MOD advances its scheduler once per frame and
        /// resumes the code after <c>await</c> until the returned Task completes.
        /// </summary>
        [NonSerialized]
        private VzAsyncOperation _asyncOperation;

        /// <summary>
        /// The name of the class that contains the entry method.
        /// </summary>
        [ProgramNodeProperty]
        private string _className = "MyExpression";

        /// <summary>
        /// The name of the method called when the expression is evaluated.
        /// </summary>
        [ProgramNodeProperty]
        private string _methodName = "Evaluate";

        /// <summary>
        /// Initializes a new instance of the <see cref="VZCodeCSharpExpression"/> class.
        /// </summary>
        public VZCodeCSharpExpression()
        {
            Style = VizzyBlockRegistration.CSharpBlockStyleId;
            InitializeExpressions(new ProgramExpression[0]);
        }

        /// <summary>
        /// Gets or sets the C# code of the definition.
        /// </summary>
        public string Code
        {
            get { return _code; }
            set { _code = value; _errorLogged = false; ResetCoroutine(); }
        }

        /// <summary>
        /// Gets or sets the class name containing the entry method.
        /// </summary>
        public string ClassName
        {
            get { return _className; }
            set { _className = value; _errorLogged = false; ResetCoroutine(); }
        }

        /// <summary>
        /// Gets or sets the entry method name invoked when this expression is called.
        /// </summary>
        public string MethodName
        {
            get { return _methodName; }
            set { _methodName = value; _errorLogged = false; ResetCoroutine(); }
        }

        /// <summary>
        /// Evaluates the custom expression by compiling its full source and invoking the
        /// configured entry method.
        /// </summary>
        public override ExpressionResult Evaluate(IThreadContext context)
        {
            try
            {
                if (_asyncOperation != null)
                {
                    return AdvanceAsync(context);
                }

                if (_coroutine != null)
                {
                    return AdvanceCoroutine(context);
                }

                object value;
                VzAsyncOperation asyncOperation = VzAsyncOperation.Start(
                    delegate
                    {
                        return CSharpExpressionCompiler.InvokeRaw(
                            Code, ClassName, MethodName, context);
                    },
                    out value);

                if (asyncOperation != null)
                {
                    _asyncOperation = asyncOperation;
                    if (asyncOperation.IsCompleted)
                    {
                        return CompleteAsync();
                    }

                    // Do not advance the new operation in the frame it starts. Its first
                    // wait resumes on the next frame, exactly like yield return.
                    Vz.RequestWait(context);
                    return new ExpressionResult();
                }

                IEnumerator coroutine = AsCoroutine(value);
                if (coroutine != null)
                {
                    _coroutine = coroutine;
                    _coroutineWait = 0.0;
                    return AdvanceCoroutine(context);
                }

                return CSharpExpressionCompiler.ToExpressionResult(value);
            }
            catch (Exception ex)
            {
                if (_asyncOperation == null && Vz.IsWaitException(ex))
                {
                    // Wait request is already set; return normally so the game's
                    // CallCustomExpression pops its stack frame. The call block sees the
                    // pending request and waits for this frame.
                    return new ExpressionResult();
                }

                RuntimeErrors.Report(ex, ClassName);
                ResetCoroutine();

                if (!_errorLogged)
                {
                    _errorLogged = true;
                    Exception actual = ex;
                    TargetInvocationException invocation = ex as TargetInvocationException;
                    if (invocation != null && invocation.InnerException != null)
                    {
                        actual = invocation.InnerException;
                    }

                    string message = "C# expression '" + (Name ?? "<unnamed>") +
                        "' failed: " + actual;

                    if (context != null && context.Log != null)
                    {
                        context.Log.LogError(message, context, this);
                    }

                    // The flight log is only visible in game; also write to the player log
                    // so compile/runtime failures can be diagnosed afterwards.
                    UnityEngine.Debug.LogError("[VZCode] " + message);
                }

                return new ExpressionResult();
            }
        }

        private ExpressionResult AdvanceCoroutine(IThreadContext context)
        {
            if (_coroutineWait > 0.0)
            {
                _coroutineWait -= context == null ? 0.0 : context.DeltaTime;
                if (_coroutineWait > 0.0)
                {
                    Vz.RequestWait(context);
                    return new ExpressionResult();
                }
            }

            if (_coroutine.MoveNext())
            {
                double seconds = 0.0;
                try
                {
                    seconds = Convert.ToDouble(_coroutine.Current);
                }
                catch (Exception)
                {
                    seconds = 0.0;
                }

                if (seconds < 0.0)
                {
                    seconds = 0.0;
                }

                _coroutineWait = seconds;
                Vz.RequestWait(context);
                return new ExpressionResult();
            }

            ResetCoroutine();
            return new ExpressionResult();
        }

        private ExpressionResult AdvanceAsync(IThreadContext context)
        {
            _asyncOperation.Tick(context == null ? 0.0 : context.DeltaTime);
            if (_asyncOperation.IsCompleted)
            {
                return CompleteAsync();
            }

            Vz.RequestWait(context);
            return new ExpressionResult();
        }

        private ExpressionResult CompleteAsync()
        {
            object result = _asyncOperation.GetResult();
            _asyncOperation = null;
            return CSharpExpressionCompiler.ToExpressionResult(result);
        }

        private static IEnumerator AsCoroutine(object value)
        {
            if (value == null || value is string)
            {
                return null;
            }

            // Ask IEnumerable for its enumerator first: compiler-generated iterators
            // often implement IEnumerator on the same object, and that object only starts
            // running after GetEnumerator().
            IEnumerable sequence = value as IEnumerable;
            if (sequence != null)
            {
                return sequence.GetEnumerator();
            }

            return value as IEnumerator;
        }

        private void ResetCoroutine()
        {
            if (_coroutine != null)
            {
                IDisposable disposable = _coroutine as IDisposable;
                if (disposable != null)
                {
                    disposable.Dispose();
                }
            }

            _coroutine = null;
            _coroutineWait = 0.0;
            _asyncOperation = null;
        }
    }
}
