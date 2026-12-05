using System;
using System.Collections.Generic;
using System.IO;

namespace Server.Misc
{
    internal static class FrostAndEmberLegacyFenceLayout
    {
        internal const int Joint = 0x085C;
        internal const int RailX = 0x085D;
        internal const int RailY = 0x085E;
        internal const int Post = 0x085F;
        internal const int NoticeX = 0x0BCF;
        internal const int NoticeY = 0x0BD0;
        internal const int SignSupportX = 0x0B99;
        internal const int SignSupportY = 0x0B9A;
        private const int SignInterval = 21;

        internal struct Marker
        {
            internal readonly int Graphic;
            internal readonly Point3D Location;

            internal Marker(int graphic, Point3D location)
            {
                Graphic = graphic;
                Location = location;
            }
        }

        internal static bool IsNotice(int graphic)
        {
            return graphic == NoticeX || graphic == NoticeY;
        }

        internal static IList<Marker> Build(Rectangle2D[] areas, Point2D firstSign,
            string originalMapPath, string originalIndexPath, string originalStaticsPath, int mapWidth, int mapHeight)
        {
            var protectedTiles = new HashSet<Point2D>();
            foreach (Rectangle2D area in areas)
            {
                for (int x = area.X; x < area.End.X; ++x)
                    for (int y = area.Y; y < area.End.Y; ++y)
                        protectedTiles.Add(new Point2D(x, y));
            }

            // Use squares with all four vertices in protected tiles. An outside road tile
            // never receives even the anchor of a fence graphic.
            var interior = new HashSet<Point2D>();
            foreach (Point2D p in protectedTiles)
                if (protectedTiles.Contains(Shift(p, 1, 0)) &&
                    protectedTiles.Contains(Shift(p, 0, 1)) && protectedTiles.Contains(Shift(p, 1, 1)))
                    interior.Add(p);

            var next = new Dictionary<Point2D, Point2D>();
            foreach (Point2D p in interior)
            {
                Point2D east = Shift(p, 1, 0);
                Point2D south = Shift(p, 0, 1);
                Point2D diagonal = Shift(p, 1, 1);
                if (!interior.Contains(Shift(p, 0, -1))) next.Add(p, east);
                if (!interior.Contains(east)) next.Add(east, diagonal);
                if (!interior.Contains(south)) next.Add(diagonal, south);
                if (!interior.Contains(Shift(p, -1, 0))) next.Add(south, p);
            }

            List<Point2D> contour = TraceContour(next, firstSign);
            var result = new List<Marker>();
            using (var original = new OriginalTerrain(originalMapPath, mapWidth, mapHeight))
            using (var index = OpenData(originalIndexPath))
            using (var statics = OpenData(originalStaticsPath))
            {
                for (int i = 0; i < contour.Count; ++i)
                {
                    Point2D vertex = contour[i];
                    Point2D before = Wrapped(contour, i - 1);
                    Point2D after = Wrapped(contour, i + 1);

                    // Stock X and Y rails each attach to the immediately previous
                    // tile in that axis. Connect both with the matching corner or post.
                    Point2D west = Shift(vertex, -1, 0);
                    Point2D north = Shift(vertex, 0, -1);
                    bool fromX = before == west || after == west;
                    bool fromY = before == north || after == north;
                    int graphic = fromX ? (fromY ? Joint : RailX) : (fromY ? RailY : Post);
                    result.Add(new Marker(graphic, original.OnGround(vertex)));
                }

                AddNotices(result, contour, interior, next, original,
                    point => HasOriginalStatic(point, mapHeight / 8, index, statics));
            }
            return result;
        }

        private static Point2D Shift(Point2D p, int dx, int dy)
        {
            return new Point2D(p.X + dx, p.Y + dy);
        }

        private static Point2D Wrapped(List<Point2D> contour, int index)
        {
            return contour[(index + contour.Count) % contour.Count];
        }

        private static List<Point2D> TraceContour(Dictionary<Point2D, Point2D> next, Point2D first)
        {
            if (!next.ContainsKey(first))
                throw new InvalidDataException("The FE fence sign anchor is not on its protected contour.");

            var contour = new List<Point2D>();
            Point2D vertex = first;
            do
            {
                contour.Add(vertex);
                if (!next.TryGetValue(vertex, out vertex) || contour.Count > next.Count)
                    throw new InvalidDataException("The FE fence contour is not closed.");
            }
            while (vertex != first);

            if (contour.Count != next.Count)
                throw new InvalidDataException("The FE fence contour must be one uninterrupted boundary.");

            return contour;
        }

        private static void AddNotices(List<Marker> result, List<Point2D> contour,
            HashSet<Point2D> interior, Dictionary<Point2D, Point2D> perimeter, OriginalTerrain original,
            Func<Point2D, bool> hasOriginalStatic)
        {
            int count = Math.Max(1, (contour.Count + SignInterval / 2) / SignInterval);
            var signTiles = new HashSet<Point2D>();
            for (int i = 0; i < count; ++i)
            {
                int desired = i * contour.Count / count;
                bool placed = false;
                for (int attempt = 0; attempt <= 6; ++attempt)
                {
                    int shift = (attempt & 1) == 0 ? -(attempt / 2) : (attempt + 1) / 2;
                    int index = desired + shift;
                    Point2D current = Wrapped(contour, index);
                    Point2D before = Wrapped(contour, index - 1);
                    Point2D after = Wrapped(contour, index + 1);
                    int dx = after.X - current.X, dy = after.Y - current.Y;
                    if (current.X - before.X != dx || current.Y - before.Y != dy)
                        continue;

                    Point2D sign = Shift(current, -dy, dx);
                    if (!interior.Contains(sign) || perimeter.ContainsKey(sign) ||
                        hasOriginalStatic(sign) || !signTiles.Add(sign))
                        continue;

                    Point3D location = original.OnGround(sign);
                    result.Add(new Marker(dx == 0 ? SignSupportY : SignSupportX, location));
                    result.Add(new Marker(dx == 0 ? NoticeY : NoticeX, location));
                    placed = true;
                    break;
                }

                if (!placed)
                    throw new InvalidDataException("No clear FE fence notice location near " + contour[desired] + ".");
            }
        }

        private static BinaryReader OpenData(string path)
        {
            return new BinaryReader(File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
        }

        private static bool HasOriginalStatic(Point2D tile, int blockHeight, BinaryReader index, BinaryReader statics)
        {
            const int staticIndexRecordBytes = 12;
            const int staticTileBytes = 7;
            long block = (long)(tile.X / 8) * blockHeight + tile.Y / 8;
            index.BaseStream.Position = block * staticIndexRecordBytes;
            int offset = index.ReadInt32();
            int length = index.ReadInt32();
            if (offset < 0 || length <= 0)
                return false;

            for (int i = 0; i < length / staticTileBytes; ++i)
            {
                statics.BaseStream.Position = (long)offset + i * staticTileBytes + 2;
                if (statics.ReadByte() == (tile.X & 7) && statics.ReadByte() == (tile.Y & 7))
                    return true;
            }

            return false;
        }

        private sealed class OriginalTerrain : IDisposable
        {
            private const int LandBlockBytes = 196;
            private readonly BinaryReader Reader;
            private readonly int BlockHeight;

            internal OriginalTerrain(string path, int width, int height)
            {
                BlockHeight = height / 8;
                var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                if (stream.Length != (long)(width / 8) * BlockHeight * LandBlockBytes)
                {
                    stream.Dispose();
                    throw new InvalidDataException("Unexpected original MUL size for FE fence: " + path);
                }
                Reader = new BinaryReader(stream);
            }

            private int Z(int x, int y)
            {
                long block = (long)(x / 8) * BlockHeight + y / 8;
                Reader.BaseStream.Position = block * LandBlockBytes + 4 + ((y & 7) * 8 + (x & 7)) * 3 + 2;
                return Reader.ReadSByte();
            }

            internal Point3D OnGround(Point2D p)
            {
                int top = Z(p.X, p.Y);
                int bottom = Z(p.X + 1, p.Y + 1);
                int left = Z(p.X, p.Y + 1);
                int right = Z(p.X + 1, p.Y);
                int sum = Math.Abs(top - bottom) > Math.Abs(left - right) ? left + right : top + bottom;
                return new Point3D(p.X, p.Y, sum >> 1);
            }

            public void Dispose()
            {
                Reader.Dispose();
            }
        }
    }
}
