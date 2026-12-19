#nullable enable
using DevExpress.Data.Filtering;
using DevExpress.Data.Filtering.Exceptions;
using DevExpress.Data.Filtering.Helpers;

namespace XafAIReportDesigner.Module.Services
{
    /// <summary>One field path of an expression, such as OrdersCustomers.CompanyName.</summary>
    /// <param name="Entity">The entity whose row the path starts from.</param>
    /// <param name="IsCollection">The path names the rows an aggregate runs over: [Path].Sum(...).</param>
    /// <param name="InAggregate">The path is inside an aggregate.</param>
    /// <param name="Nested">The path is inside a collection aggregate, so Entity is not the expression's own entity.</param>
    /// <param name="Compared">The path is only tested (a comparison, Is Null, an aggregate's condition): its value is not printed.</param>
    internal record FieldPath(string Entity, string Path, bool IsCollection, bool InAggregate, bool Nested, bool Compared);

    /// <summary>
    /// Visits every field path of a criteria expression together with the entity it is evaluated
    /// on, and replaces the paths for which the callback returns another one. Inside
    /// [OrdersOrderItems].Sum(...) that entity is OrderItems, which a text search cannot see.
    /// </summary>
    internal sealed class FieldPathRewriter : ClientCriteriaLazyPatcherBase.AggregatesCommonProcessingBase
    {
        private readonly Dictionary<(string, string), string> _relations;
        private readonly Func<FieldPath, string> _rewrite;
        private string? _entity;
        private bool _inAggregate, _nested, _compared;

        private FieldPathRewriter(string entity, Dictionary<(string, string), string> relations, Func<FieldPath, string> rewrite) =>
            (_entity, _relations, _rewrite) = (entity, relations, rewrite);

        public static CriteriaOperator Rewrite(CriteriaOperator expression, string entity,
            Dictionary<(string, string), string> relations, Func<FieldPath, string> rewrite) =>
            new FieldPathRewriter(entity, relations, rewrite).Process(expression);

        /// <summary>Text version. An expression that does not parse, or needs no change, comes back as it was.</summary>
        public static string Rewrite(string expression, string entity,
            Dictionary<(string, string), string> relations, Func<FieldPath, string> rewrite)
        {
            CriteriaOperator parsed;
            try { parsed = CriteriaOperator.Parse(expression); }
            catch (CriteriaParserException) { return expression; } // ValidateBindings reports it
            var result = Rewrite(parsed, entity, relations, rewrite);
            return ReferenceEquals(parsed, result) ? expression : result.ToString();
        }

        public static List<FieldPath> Paths(string expression, string entity, Dictionary<(string, string), string> relations)
        {
            var paths = new List<FieldPath>();
            Rewrite(expression, entity, relations, p => { paths.Add(p); return p.Path; });
            return paths;
        }

        public override CriteriaOperator Visit(OperandProperty theOperand) => Patch(theOperand, isCollection: false);

        public override CriteriaOperator Visit(BinaryOperator theOperator) =>
            theOperator.OperatorType is BinaryOperatorType.Equal or BinaryOperatorType.NotEqual or BinaryOperatorType.Less
                or BinaryOperatorType.LessOrEqual or BinaryOperatorType.Greater or BinaryOperatorType.GreaterOrEqual
                ? Compared(() => base.Visit(theOperator)) : base.Visit(theOperator);

        public override CriteriaOperator Visit(UnaryOperator theOperator) =>
            theOperator.OperatorType == UnaryOperatorType.IsNull ? Compared(() => base.Visit(theOperator)) : base.Visit(theOperator);

        public override CriteriaOperator Visit(InOperator theOperator) => Compared(() => base.Visit(theOperator));

        public override CriteriaOperator Visit(FunctionOperator theOperator) =>
            theOperator.OperatorType == FunctionOperatorType.IsNullOrEmpty
            || theOperator.OperatorType == FunctionOperatorType.IsNull && theOperator.Operands.Count == 1
                ? Compared(() => base.Visit(theOperator)) : base.Visit(theOperator);

        private CriteriaOperator Compared(Func<CriteriaOperator> visit)
        {
            var compared = _compared;
            _compared = true;
            try { return visit(); }
            finally { _compared = compared; }
        }

        public override CriteriaOperator Visit(AggregateOperand theOperand)
        {
            var (entity, inAggregate, nested) = (_entity, _inAggregate, _nested);
            var collection = theOperand.IsTopLevel ? theOperand.CollectionProperty : Patch(theOperand.CollectionProperty, isCollection: true);
            _inAggregate = true;
            if (!theOperand.IsTopLevel)
            {
                _nested = true;
                foreach (var segment in collection.PropertyName.Split('.'))
                    _entity = _entity != null && _relations.TryGetValue((_entity, segment), out var next) ? next : null;
            }
            try
            {
                return theOperand.AggregateType == Aggregate.Custom
                    ? NewIfDifferent(theOperand, collection, Process(theOperand.CustomAggregateOperands), Compared(() => Process(theOperand.Condition)))
                    : NewIfDifferent(theOperand, collection, Process(theOperand.AggregatedExpression), Compared(() => Process(theOperand.Condition)));
            }
            finally { (_entity, _inAggregate, _nested) = (entity, inAggregate, nested); }
        }

        private OperandProperty Patch(OperandProperty property, bool isCollection)
        {
            // An unresolved collection is reported by itself; ^ (the parent row) is left alone.
            if (_entity == null || property.PropertyName.Contains('^')) return property;
            var path = _rewrite(new FieldPath(_entity, property.PropertyName, isCollection, _inAggregate, _nested, _compared));
            return path == property.PropertyName ? property : new OperandProperty(path);
        }
    }

    /// <summary>Replaces the aggregates that run over a band's own rows: Sum(...), not [Relation].Sum(...).</summary>
    internal sealed class RootAggregateRewriter(Func<AggregateOperand, CriteriaOperator> rewrite)
        : ClientCriteriaLazyPatcherBase.AggregatesAsIsBase
    {
        public static string Rewrite(string expression, Func<AggregateOperand, CriteriaOperator> rewrite)
        {
            CriteriaOperator parsed;
            try { parsed = CriteriaOperator.Parse(expression); }
            catch (CriteriaParserException) { return expression; } // ValidateBindings reports it
            var result = new RootAggregateRewriter(rewrite).Process(parsed);
            return ReferenceEquals(parsed, result) ? expression : result.ToString();
        }

        public override CriteriaOperator Visit(AggregateOperand theOperand) =>
            theOperand.IsTopLevel ? rewrite(theOperand) : theOperand;
    }
}
