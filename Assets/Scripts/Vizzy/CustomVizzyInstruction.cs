namespace Assets.Scripts.Vizzy
{
    using System;
    using ModApi.Craft.Program;
    using ModApi.Craft.Program.Instructions;

    /// <summary>
    /// A minimal custom Vizzy instruction used to test whether a mod can add its own
    /// named block to the Vizzy toolbox and have it round-trip through the program XML.
    /// </summary>
    [Serializable]
    public class CustomVizzyInstruction : ProgramInstruction
    {
        /// <summary>
        /// The label shown in the block. Serialized as the "label" XML attribute by
        /// <see cref="ProgramNodePropertyAttribute"/>.
        /// </summary>
        [ProgramNodeProperty]
        private string _label = "My Block";

        /// <summary>
        /// Used only to log once when the block first executes in flight.
        /// </summary>
        [NonSerialized]
        private bool _logged;

        /// <summary>
        /// Initializes a new instance of the <see cref="CustomVizzyInstruction"/> class.
        /// Code-created instances (toolbox templates and blocks added from the naming
        /// dialog) need a style and an expression array; deserialized instances get the
        /// style from XML and an empty expression array from the serializer.
        /// </summary>
        public CustomVizzyInstruction()
        {
            Style = VizzyBlockRegistration.StyleId;
            InitializeExpressions(new ProgramExpression[0]);
        }

        /// <summary>
        /// Gets or sets the label of this block.
        /// </summary>
        public string Label
        {
            get { return _label; }
            set { _label = value; }
        }

        /// <summary>
        /// Executes the block. This test block only writes a single line to the Unity log
        /// and then continues with the next instruction.
        /// </summary>
        public override ProgramInstruction Execute(IThreadContext context)
        {
            if (!_logged)
            {
                _logged = true;
                UnityEngine.Debug.Log("[VizzyCodeLegacyBlock] Executed. Label = " + _label);
            }

            return Next;
        }
    }
}
