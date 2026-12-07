using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;

namespace Poyo.AvatarToolbox.NftSettingHelper.Editor
{
    internal sealed class NftExpressionResult
    {
        internal readonly string Error;
        internal readonly string Warning;
        internal readonly int Instructions;

        internal NftExpressionResult(string error, string warning, int instructions)
        {
            Error = error;
            Warning = warning;
            Instructions = instructions;
        }
    }

    internal static class NftExpressionValidator
    {
        public const string ValidationNotice = "これは編集時の簡易チェックです。最終確認は VRC Avatar Descriptor のインスペクターで行ってください。";
        private const int MaxLength = 1024;
        private const int MaxTokens = 256;
        private const int MaxDepth = 32;
        private const int MaxInstructions = 256;
        private const int MaxTotalInstructions = 2048;

        private enum Kind { Number, Identifier, Operator, Open, Close, Comma, Function }

        private struct Token
        {
            internal Kind Kind;
            internal string Text;
            internal int Position;
            internal int Arity;
            internal int Commas;
        }

        // NOTE: この検証は式の簡易チェックであり、最終確認は VRC Avatar Descriptor のインスペクターで行う。
        internal static NftExpressionResult Validate(string expression, bool useAllTrackingKeys,
            string lipSync)
        {
            if (expression == null)
            {
                expression = string.Empty;
            }
            if (expression.Length > MaxLength)
            {
                return Fail("式が 1024 文字を超えています。", 0);
            }
            List<Token> tokens = new List<Token>();
            string error = Lex(expression, tokens);
            if (error != null)
            {
                return Fail(error, 0);
            }
            if (tokens.Count == 0)
            {
                return Fail("位置 1: 式が空です。", 0);
            }
            List<Token> output = new List<Token>();
            Stack<Token> operators = new Stack<Token>();
            bool expectOperand = true;
            int depth = 0;
            string warning = null;
            for (int i = 0; i < tokens.Count; i++)
            {
                Token token = tokens[i];
                if (token.Kind == Kind.Number || token.Kind == Kind.Identifier)
                {
                    if (!expectOperand)
                    {
                        return FailAt(token, "演算子が必要です。", output.Count);
                    }
                    if (token.Kind == Kind.Identifier && i + 1 < tokens.Count &&
                        tokens[i + 1].Kind == Kind.Open)
                    {
                        int arity = FunctionArity(token.Text);
                        if (arity < 0)
                        {
                            return FailAt(token, "未対応の関数です。", output.Count);
                        }
                        token.Kind = Kind.Function;
                        token.Arity = arity;
                        operators.Push(token);
                        continue;
                    }
                    if (token.Kind == Kind.Identifier)
                    {
                        error = CheckIdentifier(token.Text, useAllTrackingKeys, lipSync,
                            ref warning);
                        if (error != null)
                        {
                            return FailAt(token, error, output.Count);
                        }
                    }
                    output.Add(token);
                    expectOperand = false;
                }
                else if (token.Kind == Kind.Open)
                {
                    if (!expectOperand)
                    {
                        return FailAt(token, "演算子が必要です。", output.Count);
                    }
                    depth++;
                    if (depth > MaxDepth)
                    {
                        return FailAt(token, "括弧の深さが 32 を超えています。", output.Count);
                    }
                    operators.Push(token);
                    expectOperand = true;
                }
                else if (token.Kind == Kind.Comma || token.Kind == Kind.Close)
                {
                    while (operators.Count > 0 && operators.Peek().Kind != Kind.Open)
                    {
                        output.Add(operators.Pop());
                    }
                    if (operators.Count == 0)
                    {
                        return FailAt(token, "対応する開き括弧がありません。", output.Count);
                    }
                    Token open = operators.Pop();
                    bool function = operators.Count > 0 &&
                        operators.Peek().Kind == Kind.Function;
                    if (token.Kind == Kind.Comma)
                    {
                        if (!function || expectOperand)
                        {
                            return FailAt(token, "関数の引数が不正です。", output.Count);
                        }
                        open.Commas++;
                        operators.Push(open);
                        expectOperand = true;
                    }
                    else
                    {
                        depth--;
                        if (expectOperand && !(function && open.Commas == 0))
                        {
                            return FailAt(token, "括弧内の式が不完全です。", output.Count);
                        }
                        if (function)
                        {
                            Token call = operators.Pop();
                            int arguments = expectOperand ? 0 : open.Commas + 1;
                            if (arguments != call.Arity)
                            {
                                return FailAt(call, string.Format("引数は {0} 個必要です。",
                                    call.Arity), output.Count);
                            }
                            output.Add(call);
                        }
                        expectOperand = false;
                    }
                }
                else
                {
                    if (expectOperand && token.Text != "-")
                    {
                        return FailAt(token, "オペランドが必要です。", output.Count);
                    }
                    if (expectOperand)
                    {
                        token.Arity = 1;
                    }
                    else
                    {
                        token.Arity = 2;
                    }
                    while (operators.Count > 0 && operators.Peek().Kind == Kind.Operator &&
                        (Precedence(operators.Peek()) > Precedence(token) ||
                            (token.Arity == 2 &&
                                Precedence(operators.Peek()) == Precedence(token))))
                    {
                        output.Add(operators.Pop());
                    }
                    operators.Push(token);
                    expectOperand = true;
                }
                if (output.Count > MaxInstructions)
                {
                    return FailAt(token, "命令数が 256 を超えています。", output.Count);
                }
            }
            if (expectOperand)
            {
                return Fail("式が不完全です。", output.Count);
            }
            while (operators.Count > 0)
            {
                Token token = operators.Pop();
                if (token.Kind != Kind.Operator)
                {
                    return FailAt(token, "括弧が閉じられていません。", output.Count);
                }
                output.Add(token);
            }
            if (output.Count > MaxInstructions)
            {
                return Fail("命令数が 256 を超えています。", output.Count);
            }
            int stack = 0;
            foreach (Token token in output)
            {
                int arity = token.Kind == Kind.Operator || token.Kind == Kind.Function ?
                    token.Arity : 0;
                if (stack < arity)
                {
                    return FailAt(token, "評価スタックが不足しています。", output.Count);
                }
                stack += 1 - arity;
                if (stack > MaxDepth)
                {
                    return FailAt(token, "評価スタックの深さが 32 を超えています。",
                        output.Count);
                }
            }
            if (stack != 1)
            {
                return Fail("式が不完全です。", output.Count);
            }
            return new NftExpressionResult(null, warning, output.Count);
        }

        internal static int CountCustomInstructions(SerializedProperty behaviors,
            bool useAllTrackingKeys, string lipSync)
        {
            int total = 0;
            if (behaviors == null)
            {
                return 0;
            }
            for (int i = 0; i < behaviors.arraySize; i++)
            {
                SerializedProperty behavior = behaviors.GetArrayElementAtIndex(i);
                if (NftSdkFields.GetEnumName(behavior.FindPropertyRelative(
                    NftSdkFields.BehaviorCombineMode)) != "Custom")
                {
                    continue;
                }
                string expression = behavior.FindPropertyRelative(
                    NftSdkFields.BehaviorCustomExpression).stringValue;
                NftExpressionResult result = Validate(expression, useAllTrackingKeys, lipSync);
                if (result.Error == null)
                {
                    total += result.Instructions;
                }
            }
            return total;
        }

        internal static bool ExceedsTotal(int instructions)
        {
            return instructions > MaxTotalInstructions;
        }

        private static string Lex(string expression, List<Token> tokens)
        {
            for (int i = 0; i < expression.Length;)
            {
                char c = expression[i];
                if (char.IsWhiteSpace(c))
                {
                    i++;
                    continue;
                }
                int start = i;
                Kind kind;
                if (IsLetter(c) || c == '_')
                {
                    kind = Kind.Identifier;
                    i++;
                    while (i < expression.Length &&
                        (IsLetter(expression[i]) || IsDigit(expression[i]) ||
                            expression[i] == '_'))
                    {
                        i++;
                    }
                }
                else if (IsDigit(c) || c == '.')
                {
                    kind = Kind.Number;
                    bool dot = false;
                    bool digit = false;
                    while (i < expression.Length &&
                        (IsDigit(expression[i]) || expression[i] == '.'))
                    {
                        if (expression[i] == '.')
                        {
                            if (dot)
                            {
                                return string.Format("位置 {0}: 数値が不正です。", i + 1);
                            }
                            dot = true;
                        }
                        else
                        {
                            digit = true;
                        }
                        i++;
                    }
                    string literal = expression.Substring(start, i - start);
                    float value;
                    if (!digit || literal.Length > 20 ||
                        !float.TryParse(literal, NumberStyles.Float,
                            CultureInfo.InvariantCulture, out value) ||
                        float.IsNaN(value) || float.IsInfinity(value) ||
                        Math.Abs(value) > 10000f)
                    {
                        return string.Format("位置 {0}: 数値リテラルが範囲外です。", start + 1);
                    }
                }
                else
                {
                    i++;
                    if (c == '+' || c == '-' || c == '*' || c == '/')
                    {
                        kind = Kind.Operator;
                    }
                    else if (c == '(')
                    {
                        kind = Kind.Open;
                    }
                    else if (c == ')')
                    {
                        kind = Kind.Close;
                    }
                    else if (c == ',')
                    {
                        kind = Kind.Comma;
                    }
                    else
                    {
                        return string.Format("位置 {0}: 未対応の文字です。", start + 1);
                    }
                }
                tokens.Add(new Token { Kind = kind,
                    Text = expression.Substring(start, i - start), Position = start + 1 });
                if (tokens.Count > MaxTokens)
                {
                    return string.Format("位置 {0}: トークン数が 256 を超えています。", start + 1);
                }
            }
            return null;
        }

        private static string CheckIdentifier(string name, bool all, string lipSync,
            ref string warning)
        {
            if (name == "Voice")
            {
                return null;
            }
            NftKeyInfo key = NftKeyCatalog.Find(name);
            if (key != null)
            {
                return all || key.IsBasic ? null : "非基本キーを使うには「すべてのトラッキングキーを使う」を有効にしてください。";
            }
            if (name.StartsWith("Viseme_", StringComparison.Ordinal))
            {
                string slot = name.Substring(7);
                if (Array.IndexOf(NftKeyCatalog.VisemeSlots, slot) < 0)
                {
                    return "未対応の Viseme 名です。";
                }
                if (lipSync != "VisemeBlendShapeFaceTracking")
                {
                    warning = "Viseme を参照するには LipSync を Viseme BlendShape Face Tracking にしてください。";
                }
                return null;
            }
            return "不明な識別子です。";
        }

        private static int FunctionArity(string name)
        {
            if (name == "abs")
            {
                return 1;
            }
            if (name == "min" || name == "max")
            {
                return 2;
            }
            if (name == "clamp")
            {
                return 3;
            }
            return -1;
        }

        private static int Precedence(Token token)
        {
            if (token.Arity == 1)
            {
                return 3;
            }
            return token.Text == "*" || token.Text == "/" ? 2 : 1;
        }

        private static bool IsLetter(char c)
        {
            return c >= 'A' && c <= 'Z' || c >= 'a' && c <= 'z';
        }

        private static bool IsDigit(char c)
        {
            return c >= '0' && c <= '9';
        }

        private static NftExpressionResult FailAt(Token token, string message, int count)
        {
            return Fail(string.Format("位置 {0}: {1}", token.Position, message), count);
        }

        private static NftExpressionResult Fail(string message, int count)
        {
            return new NftExpressionResult(message, null, count);
        }
    }
}
