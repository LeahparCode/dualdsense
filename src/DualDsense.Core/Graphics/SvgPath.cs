using System.Globalization;

namespace DualDsense.Core.Graphics;

public enum PathCommandKind
{
    MoveTo,
    LineTo,
    CubicTo,
    QuadTo,
    Close,
}

/// <summary>Um comando de desenho com coordenadas absolutas (pontos não usados ficam zerados).</summary>
public readonly record struct PathCommand(PathCommandKind Kind, float X1 = 0, float Y1 = 0, float X2 = 0, float Y2 = 0, float X = 0, float Y = 0);

/// <summary>
/// Lê o subconjunto de caminhos SVG usado nos desenhos do app: M, L, H, V, C, Q e Z,
/// em maiúsculas (absoluto) ou minúsculas (relativo). Leve e sem dependências.
/// </summary>
public static class SvgPath
{
    public static IReadOnlyList<PathCommand> Parse(string data)
    {
        var result = new List<PathCommand>();
        if (string.IsNullOrWhiteSpace(data))
        {
            return result;
        }

        var tokens = Tokenize(data);
        int i = 0;
        char command = 'M';
        float x = 0, y = 0, startX = 0, startY = 0;

        while (i < tokens.Count)
        {
            if (tokens[i] is { Length: 1 } t && char.IsLetter(t[0]))
            {
                command = t[0];
                i++;
                if (char.ToUpperInvariant(command) == 'Z')
                {
                    result.Add(new PathCommand(PathCommandKind.Close));
                    x = startX;
                    y = startY;
                    continue;
                }
            }

            bool relative = char.IsLower(command);
            float Num()
            {
                if (i >= tokens.Count || !float.TryParse(tokens[i], NumberStyles.Float, CultureInfo.InvariantCulture, out float v))
                {
                    throw new FormatException($"Número esperado no caminho SVG perto de \"{(i < tokens.Count ? tokens[i] : "fim")}\".");
                }

                i++;
                return v;
            }

            switch (char.ToUpperInvariant(command))
            {
                case 'M':
                {
                    float nx = Num() + (relative ? x : 0), ny = Num() + (relative ? y : 0);
                    result.Add(new PathCommand(PathCommandKind.MoveTo, X: nx, Y: ny));
                    (x, y, startX, startY) = (nx, ny, nx, ny);
                    command = relative ? 'l' : 'L'; // pares seguintes são linhas
                    break;
                }

                case 'L':
                {
                    float nx = Num() + (relative ? x : 0), ny = Num() + (relative ? y : 0);
                    result.Add(new PathCommand(PathCommandKind.LineTo, X: nx, Y: ny));
                    (x, y) = (nx, ny);
                    break;
                }

                case 'H':
                    x = Num() + (relative ? x : 0);
                    result.Add(new PathCommand(PathCommandKind.LineTo, X: x, Y: y));
                    break;

                case 'V':
                    y = Num() + (relative ? y : 0);
                    result.Add(new PathCommand(PathCommandKind.LineTo, X: x, Y: y));
                    break;

                case 'C':
                {
                    float ox = relative ? x : 0, oy = relative ? y : 0;
                    float x1 = Num() + ox, y1 = Num() + oy, x2 = Num() + ox, y2 = Num() + oy, nx = Num() + ox, ny = Num() + oy;
                    result.Add(new PathCommand(PathCommandKind.CubicTo, x1, y1, x2, y2, nx, ny));
                    (x, y) = (nx, ny);
                    break;
                }

                case 'Q':
                {
                    float ox = relative ? x : 0, oy = relative ? y : 0;
                    float x1 = Num() + ox, y1 = Num() + oy, nx = Num() + ox, ny = Num() + oy;
                    result.Add(new PathCommand(PathCommandKind.QuadTo, x1, y1, X: nx, Y: ny));
                    (x, y) = (nx, ny);
                    break;
                }

                default:
                    throw new FormatException($"Comando de caminho SVG não suportado: {command}.");
            }
        }

        return result;
    }

    private static List<string> Tokenize(string data)
    {
        var tokens = new List<string>();
        int i = 0;
        while (i < data.Length)
        {
            char c = data[i];
            if (char.IsWhiteSpace(c) || c == ',')
            {
                i++;
            }
            else if (char.IsLetter(c) && c != 'e' && c != 'E')
            {
                tokens.Add(c.ToString());
                i++;
            }
            else
            {
                int start = i;
                i++;
                while (i < data.Length && (char.IsDigit(data[i]) || data[i] == '.' || data[i] == 'e' || data[i] == 'E' ||
                                           ((data[i] == '-' || data[i] == '+') && (data[i - 1] == 'e' || data[i - 1] == 'E'))))
                {
                    i++;
                }

                tokens.Add(data[start..i]);
            }
        }

        return tokens;
    }
}
