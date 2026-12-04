"use strict";

// The same layout is used by the page and the Apple TV app.
function layoutDominoes(line, spinner, north, south, availableWidth, availableHeight) {
    if (line.length === 0) return { width: 1, height: 1, tiles: [], rotated: false };
    const values = (tile) => tile.split("-").map(Number);
    const isDouble = (tile) => {
        const [left, right] = values(tile);
        return left === right;
    };
    const reverse = (tile) => values(tile).reverse().join("-");
    const add = (a, b) => ({ x: a.x + b.x, y: a.y + b.y });
    const bounds = ({ first, second }) => ({
        left: Math.min(first.x, second.x) - 1, right: Math.max(first.x, second.x) + 1,
        top: Math.min(first.y, second.y) - 1, bottom: Math.max(first.y, second.y) + 1,
    });
    const overlaps = (a, b) => a.left < b.right && a.right > b.left && a.top < b.bottom && a.bottom > b.top;
    const touches = (a, b) => a.left <= b.right && a.right >= b.left && a.top <= b.bottom && a.bottom >= b.top
        && !((a.left === b.right || a.right === b.left) && (a.top === b.bottom || a.bottom === b.top));
    const rootIndex = spinner !== null ? line.findIndex((tile) => isDouble(tile) && values(tile)[0] === spinner)
        : Math.floor(line.length / 2);
    if (rootIndex < 0) throw new Error("The dominoes spinner is missing from the line.");
    const root = line[rootIndex];
    const ratio = Math.max(0.1, Math.min(10, availableWidth / Math.max(1, availableHeight)));

    function build(factor, aspectRatio) {
        const positions = [{
            tile: root, first: { x: 1, y: 1 }, second: isDouble(root) ? { x: 1, y: 3 } : { x: 3, y: 1 },
            targets: [ ...(rootIndex === 0 ? [0] : []), ...(rootIndex === line.length - 1 ? [1] : []),
                ...(spinner !== null && north.length === 0 ? [2] : []), ...(spinner !== null && south.length === 0 ? [3] : []) ],
        }];
        const west = line.slice(0, rootIndex).reverse().map(reverse);
        const east = line.slice(rootIndex + 1);
        addArm(west, 0, (p) => ({ x: -p.x, y: (isDouble(root) ? 2 : 1) + p.y }), aspectRatio);
        addArm(east, 1, (p) => ({ x: (isDouble(root) ? 2 : 4) + p.x, y: (isDouble(root) ? 2 : 1) - p.y }), aspectRatio);
        addArm(north, 2, (p) => ({ x: 1 - p.y, y: -p.x }), 1 / aspectRatio);
        addArm(south, 3, (p) => ({ x: 1 + p.y, y: 4 + p.x }), 1 / aspectRatio);
        const rectangles = positions.map(bounds);
        const left = Math.min(...rectangles.map((r) => r.left));
        const right = Math.max(...rectangles.map((r) => r.right));
        const top = Math.min(...rectangles.map((r) => r.top));
        const bottom = Math.max(...rectangles.map((r) => r.bottom));
        return { width: right - left, height: bottom - top, rotated: false, tiles: positions.map((p) => ({
            tile: p.tile, x: Math.min(p.first.x, p.second.x) - 1 - left, y: Math.min(p.first.y, p.second.y) - 1 - top,
            rotation: p.second.x > p.first.x ? 0 : p.second.y > p.first.y ? 90 : p.second.x < p.first.x ? 180 : 270,
            targets: p.targets,
        })) };

        function addArm(tiles, target, transform, aspect) {
            if (tiles.length === 0) return;
            const initialWidth = Math.max(12, Math.ceil(Math.sqrt(tiles.length * 8 * aspect) * factor));
            const maximumWidth = Math.max(initialWidth, 4 * tiles.length + 5);
            for (let width = initialWidth; width <= maximumWidth; width += 2) {
                const placed = [];
                let remaining = 500;
                if (place(0, { x: 0, y: 0 }, 1)) {
                    placed.at(-1).targets = [target];
                    positions.push(...placed);
                    return;
                }

                function place(index, end, heading) {
                    if (index === tiles.length) return true;
                    if (--remaining < 0) return false;
                    const tile = tiles[index];
                    if (isDouble(tile)) {
                        const first = add(end, { x: heading, y: -1 });
                        return attempt(first, add(first, { x: 0, y: 2 }), add(end, { x: 2 * heading, y: 0 }), heading);
                    }
                    const first = add(end, { x: heading, y: 0 });
                    if (attempt(first, add(first, { x: 2 * heading, y: 0 }), add(end, { x: 4 * heading, y: 0 }), heading)) return true;
                    if (index > 0 && !isDouble(tiles[index - 1]) && (index + 1 === tiles.length || !isDouble(tiles[index + 1]))) {
                        const second = add(first, { x: 0, y: 2 });
                        if (attempt(first, second, add(second, { x: heading, y: 2 }), -heading)) return true;
                    }
                    return false;

                    function attempt(first, second, next, nextHeading) {
                        if (Math.min(first.x, second.x) < (index === 0 ? 1 : 3)
                            || Math.max(first.x, second.x) + 1 > width || Math.min(first.y, second.y) < -1) return false;
                        const tilePosition = { tile, first: transform(first), second: transform(second), targets: [] };
                        const rectangle = bounds(tilePosition);
                        const previous = placed.length ? placed.at(-1) : positions[0];
                        if (overlaps(rectangle, bounds(previous))
                            || positions.slice(placed.length ? 0 : 1).some((other) => touches(rectangle, bounds(other)))
                            || placed.slice(0, -1).some((other) => touches(rectangle, bounds(other)))) return false;
                        placed.push(tilePosition);
                        if (place(index + 1, next, nextHeading)) return true;
                        placed.pop();
                        return false;
                    }
                }
            }
            throw new Error("The dominoes board cannot be laid out.");
        }
    }

    function rotate(board) {
        return {
            width: board.height, height: board.width, rotated: true,
            tiles: board.tiles.map((tile) => ({
                ...tile, x: board.height - tile.y - (tile.rotation % 180 ? 4 : 2), y: tile.x,
                rotation: (tile.rotation + 90) % 360,
            })),
        };
    }

    const layouts = [0.7, 1, 1.5].flatMap((factor) => [build(factor, ratio), rotate(build(factor, 1 / ratio))]);
    return layouts.reduce((best, layout) => Math.min(availableWidth / layout.width, availableHeight / layout.height)
        > Math.min(availableWidth / best.width, availableHeight / best.height) ? layout : best);
}
