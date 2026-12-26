namespace Assets.Scripts.Vizzy
{
    using System;
    using System.Collections;
    using System.Linq;
    using System.Reflection;
    using System.Runtime.CompilerServices;
    using System.Xml.Linq;
    using ModApi.Craft.Program;

    /// <summary>
    /// Registers the custom Vizzy node types with the game's ProgramSerializer and adds
    /// the custom expression category to the toolbox XML.
    /// </summary>
    public static class VizzyBlockRegistration
    {
        // ProgramSerializer indexes both the XML tag and the CLR type's short name.
        public const string XmlName = nameof(VZCodeLegacyBlock);
        public const string StyleId = "vzcode-vizzy-block";
        public const string DefaultLabel = "My Block";
        public const string StyleFormat = "My Vizzy Block";

        /// <summary>
        /// The XML element name of the C# expression definition.
        /// </summary>
        public const string CSharpExpressionXmlName = nameof(VZCodeCSharpExpression);

        /// <summary>
        /// The XML element name of the square C# call instruction.
        /// </summary>
        public const string CSharpCallXmlName = nameof(VZCodeCSharpCall);

        /// <summary>
        /// The style of the generic square C# call block. The (0) is an empty input slot
        /// that accepts the round expression/class the user wants to run.
        /// </summary>
        public const string CSharpCallStyleId = "vzcode-call-csharp-instruction";
        public static string CSharpCallStyleFormat => L.T("执行 (0)", "Run (0)");

        /// <summary>
        /// Light-blue style used by this mod's C# definition and call blocks.
        /// </summary>
        public const string CSharpBlockStyleId = "vzcode-csharp-expression";
        public const string CSharpCallBlockStyleId = "vzcode-csharp-call";
        public const string CSharpBlockColorId = "VZCodeBlue";
        public const string CSharpBlockColor = "#5BC0EB";

        /// <summary>
        /// The toolbox category used for creating and calling C# expressions.
        /// </summary>
        public const string CSharpExpressionCategoryName = "VZCode C# Expressions";

        /// <summary>
        /// The toolbox category display name.
        /// </summary>
        public static string CSharpExpressionCategoryDisplayName => L.T("我的 C# 表达式", "My C# Expressions");

        /// <summary>
        /// The id of the game's built-in custom expression category. C# definitions are
        /// stored in FlightProgram.CustomExpressions too, so they have to be filtered out
        /// of this category while it is rebuilt.
        /// </summary>
        public const string NativeCustomExpressionsCategoryName = "Custom Expressions";

        /// <summary>
        /// The default name of a new C# expression definition.
        /// </summary>
        public static string CSharpExpressionDefaultName => L.T("我的 C# 表达式", "My C# Expressions");

        /// <summary>
        /// Native fallback until CSharpCategoryIconPatch overrides the button sprite.
        /// </summary>
        public const string CategoryIcon = "Ui/Vizzy/ToolboxIconCustomExpressions";

        private static bool _registered;

        /// <summary>
        /// Gets a value indicating whether the custom node types have been registered.
        /// </summary>
        public static bool Registered
        {
            get { return _registered; }
        }

        /// <summary>
        /// Registers the custom node types with ProgramSerializer.
        /// </summary>
        public static void Register()
        {
            if (_registered)
            {
                return;
            }

            RuntimeHelpers.RunClassConstructor(typeof(ProgramSerializer).TypeHandle);

            Type serializerType = typeof(ProgramSerializer);
            BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
            FieldInfo xmlLookupField = serializerType.GetField("_xmlNameLookup", flags);
            FieldInfo typeLookupField = serializerType.GetField("_typeNameLookup", flags);

            if (xmlLookupField == null || typeLookupField == null)
            {
                throw new InvalidOperationException(
                    "ProgramSerializer lookup fields were not found. The game may have changed.");
            }

            IDictionary xmlLookup = (IDictionary)xmlLookupField.GetValue(null);
            IDictionary typeLookup = (IDictionary)typeLookupField.GetValue(null);

            AddCreator(
                serializerType,
                xmlLookup,
                typeLookup,
                XmlName,
                typeof(VZCodeLegacyBlock),
                () => new VZCodeLegacyBlock());

            AddCreator(
                serializerType,
                xmlLookup,
                typeLookup,
                CSharpExpressionXmlName,
                typeof(VZCodeCSharpExpression),
                () => new VZCodeCSharpExpression());

            AddCreator(
                serializerType,
                xmlLookup,
                typeLookup,
                CSharpCallXmlName,
                typeof(VZCodeCSharpCall),
                () => new VZCodeCSharpCall());

            // Read both generations of XML. Only the current creator belongs in
            // typeLookup so the next save always emits the canonical VZCode names.
            RegisterReadAlias(xmlLookup, "VizzyCodeLegacyBlock", XmlName);
            RegisterReadAlias(xmlLookup, "VizzyCodeCSharpExpression", CSharpExpressionXmlName);
            RegisterReadAlias(xmlLookup, "VizzyCodeCSharpCall", CSharpCallXmlName);
            RegisterReadAlias(xmlLookup, "CustomVizzyInstruction", XmlName);
            RegisterReadAlias(xmlLookup, "CustomCSharpExpression", CSharpExpressionXmlName);
            RegisterReadAlias(xmlLookup, "CallCSharpExpressionInstruction", CSharpCallXmlName);
            _registered = true;
        }

        /// <summary>
        /// Adds the custom expression category and block styles to the VizzyToolbox XML.
        /// </summary>
        public static void PatchToolboxXml(XElement xml)
        {
            if (xml == null)
            {
                return;
            }

            XElement colors = xml.Element("Colors");
            if (colors != null &&
                !colors.Elements("Color").Any(e => (string)e.Attribute("id") == CSharpBlockColorId))
            {
                colors.Add(new XElement(
                    "Color",
                    new XAttribute("id", CSharpBlockColorId),
                    new XAttribute("color", CSharpBlockColor)));
            }

            XElement styles = xml.Element("Styles");
            if (styles != null &&
                !styles.Elements("Style").Any(e => (string)e.Attribute("id") == StyleId))
            {
                styles.Add(new XElement(
                    "Style",
                    new XAttribute("id", StyleId),
                    new XAttribute("color", "CustomInstruction"),
                    new XAttribute("format", StyleFormat),
                    new XAttribute("tooltip", "My Vizzy Block")));
            }

            if (styles != null &&
                !styles.Elements("Style").Any(e => (string)e.Attribute("id") == CSharpCallStyleId))
            {
                styles.Add(new XElement(
                    "Style",
                    new XAttribute("id", CSharpCallStyleId),
                    new XAttribute("color", "CraftInstruction"),
                    new XAttribute("textColor", CSharpBlockColorId),
                    new XAttribute("format", CSharpCallStyleFormat),
                    new XAttribute("tooltip", L.T("把要运行的 C# 类圆形块放进空槽", "Drop a round C# class block in the slot"))));
            }

            if (styles != null &&
                !styles.Elements("Style").Any(e => (string)e.Attribute("id") == CSharpBlockStyleId))
            {
                styles.Add(new XElement(
                    "Style",
                    new XAttribute("id", CSharpBlockStyleId),
                    new XAttribute("color", CSharpBlockColorId),
                    new XAttribute("format", string.Empty),
                    new XAttribute("tooltip", L.T("C# 表达式", "C# expression"))));
            }
            if (styles != null &&
                !styles.Elements("Style").Any(e => (string)e.Attribute("id") == CSharpCallBlockStyleId))
            {
                styles.Add(new XElement(
                    "Style",
                    new XAttribute("id", CSharpCallBlockStyleId),
                    new XAttribute("color", "CraftInstruction"),
                    new XAttribute("textColor", CSharpBlockColorId),
                    new XAttribute("format", string.Empty),
                    new XAttribute("tooltip", L.T("调用 C# 表达式", "Call C# expression"))));
            }

            XElement categories = xml.Element("Categories");
            if (categories != null &&
                !categories.Elements("Category").Any(e => (string)e.Attribute("name") == CSharpExpressionCategoryName))
            {
                // No static child nodes: VizzyBlockCategoryPatch fills the category with
                // CallCustomExpression blocks for the definitions in FlightProgram.
                categories.Add(new XElement(
                    "Category",
                    new XAttribute("name", CSharpExpressionCategoryName),
                    new XAttribute("displayName", CSharpExpressionCategoryDisplayName),
                    new XAttribute("icon", CategoryIcon)));
            }
        }

        private static void RegisterReadAlias(IDictionary lookup, string alias, string current)
        {
            if (!lookup.Contains(alias)) lookup.Add(alias, lookup[current]);
        }

        private static void AddCreator(
            Type serializerType,
            IDictionary xmlLookup,
            IDictionary typeLookup,
            string xmlName,
            Type nodeType,
            Func<ProgramNode> factory)
        {
            if (xmlLookup.Contains(xmlName))
            {
                return;
            }

            Type creatorType = serializerType.GetNestedType("ProgramNodeCreator", BindingFlags.NonPublic);
            if (creatorType == null)
            {
                throw new InvalidOperationException(
                    "ProgramSerializer.ProgramNodeCreator was not found. The game may have changed.");
            }

            ConstructorInfo constructor = creatorType.GetConstructor(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null,
                new Type[] { typeof(string), typeof(Type), typeof(Func<ProgramNode>) },
                null);

            if (constructor == null)
            {
                throw new InvalidOperationException(
                    "ProgramNodeCreator's constructor was not found. The game may have changed.");
            }

            object creator = constructor.Invoke(new object[] { xmlName, nodeType, factory });
            xmlLookup[xmlName] = creator;
            typeLookup[nodeType.Name] = creator;
        }
    }
}
