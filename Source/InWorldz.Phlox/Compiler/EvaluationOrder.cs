/* Copyright (c) 2026 Covey Stores
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at https://mozilla.org/MPL/2.0/.
 */

using System.Collections.Generic;
using Antlr4.Runtime.Tree;

namespace InWorldz.Phlox.Compiler
{
    /// <summary>
    /// Whether a script can tell which side of an operator ran first. Answers are kept for the operands already asked
    /// about, so a deeply nested expression is walked once.
    /// </summary>
    internal sealed class EvaluationOrder
    {
        /// <param name="Acts">An assignment, ++, -- or a call: it may change a variable or be seen from outside.</param>
        /// <param name="Reads">A variable is read.</param>
        internal readonly record struct Effects(bool Acts, bool Reads)
        {
            /// <summary>True when one side does something the other can notice.</summary>
            public bool OrderShows(Effects other)
                => (Acts && (other.Acts || other.Reads)) || (other.Acts && Reads);
        }

        private readonly Dictionary<IParseTree, Effects> _known = new Dictionary<IParseTree, Effects>();

        public Effects Of(IReadOnlyList<IParseTree> operands, int from, int to)
        {
            bool acts = false, reads = false;
            for (int i = from; i < to; i++)
            {
                Effects one = Of(operands[i]);
                acts |= one.Acts;
                reads |= one.Reads;
            }
            return new Effects(acts, reads);
        }

        public Effects Of(IParseTree operand)
        {
            if (_known.TryGetValue(operand, out Effects known)) return known;
            bool acts = false, reads = false;
            var open = new Stack<IParseTree>();
            open.Push(operand);
            while (open.Count > 0)
            {
                IParseTree node = open.Pop();
                if (_known.TryGetValue(node, out known))
                {
                    acts |= known.Acts;
                    reads |= known.Reads;
                    continue;
                }
                switch (node)
                {
                    case LSLParser.FuncCallContext:
                    case LSLParser.MethodCallPostfixContext:
                    case LSLParser.PreIncrementContext:
                    case LSLParser.PreDecrementContext:
                    case LSLParser.PostIncrementPostfixContext:
                    case LSLParser.PostDecrementPostfixContext:
                        acts = true;
                        break;
                    case LSLParser.AssignmentExpressionContext assignment when assignment.assignmentExpression(0) != null:
                        acts = true;
                        break;
                    case LSLParser.IdExprContext:
                        reads = true;
                        break;
                }
                for (int i = 0; i < node.ChildCount; i++) open.Push(node.GetChild(i));
            }
            return _known[operand] = new Effects(acts, reads);
        }
    }
}
