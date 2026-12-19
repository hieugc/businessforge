import { useMemo } from 'react';
import { parseMermaidSequence } from './sequence-svg';

/**
 * Renders a native SVG sequence diagram with lifelines and message arrows, plus expandable Mermaid text.
 */
export function SequenceDiagramSvg({ mermaidText }: { mermaidText: string }) {
  const parsed = useMemo(() => parseMermaidSequence(mermaidText), [mermaidText]);
  const colWidth = 190;
  const paddingX = 36;
  const topY = 24;
  const boxH = 34;
  const rowH = 44;
  const width = Math.max(460, parsed.participants.length * colWidth + paddingX * 2);
  const height = topY + boxH + Math.max(1, parsed.messages.length) * rowH + 40;
  const xFor = (name: string) => {
    const idx = Math.max(0, parsed.participants.indexOf(name));
    return paddingX + idx * colWidth + colWidth / 2;
  };

  return (
    <div className="bf-form-stack">
      {parsed.participants.length > 0 && (
        <div className="bf-sequence-svg-wrap">
          <svg
            width={width}
            height={height}
            viewBox={`0 0 ${width} ${height}`}
            role="img"
            aria-label="Sequence diagram SVG"
          >
            <defs>
              <marker id="bf-seq-arrow" markerWidth="8" markerHeight="8" refX="7" refY="4" orient="auto">
                <path d="M 0 0 L 8 4 L 0 8 z" fill="var(--bf-color-primary)" />
              </marker>
            </defs>
            {parsed.participants.map(p => {
              const cx = xFor(p);
              return (
                <g key={p}>
                  <rect
                    x={cx - 72}
                    y={topY}
                    width={144}
                    height={boxH}
                    rx={6}
                    fill="var(--bf-color-surface-subtle)"
                    stroke="var(--bf-color-border)"
                  />
                  <text
                    x={cx}
                    y={topY + 21}
                    textAnchor="middle"
                    fontSize={12}
                    fontWeight={600}
                    fill="var(--bf-color-text)"
                  >
                    {p}
                  </text>
                  <line
                    x1={cx}
                    y1={topY + boxH}
                    x2={cx}
                    y2={height - 16}
                    stroke="var(--bf-color-border)"
                    strokeDasharray="4 4"
                  />
                </g>
              );
            })}
            {parsed.messages.map((m, idx) => {
              const y = topY + boxH + 28 + idx * rowH;
              const x1 = xFor(m.from);
              const x2 = xFor(m.to);
              const selfCall = x1 === x2;
              return (
                <g key={`${m.from}-${m.to}-${idx}`}>
                  {selfCall ? (
                    <path
                      d={`M ${x1} ${y - 8} H ${x1 + 36} V ${y + 10} H ${x1 + 4}`}
                      fill="none"
                      stroke="var(--bf-color-primary)"
                      strokeWidth={1.6}
                      markerEnd="url(#bf-seq-arrow)"
                    />
                  ) : (
                    <line
                      x1={x1}
                      y1={y}
                      x2={x2}
                      y2={y}
                      stroke="var(--bf-color-primary)"
                      strokeWidth={1.6}
                      strokeDasharray={m.dashed ? '5 4' : undefined}
                      markerEnd="url(#bf-seq-arrow)"
                    />
                  )}
                  <text
                    x={selfCall ? x1 + 42 : (x1 + x2) / 2}
                    y={y - 6}
                    textAnchor={selfCall ? 'start' : 'middle'}
                    fontSize={11}
                    fill="var(--bf-color-text)"
                  >
                    {m.label}
                  </text>
                </g>
              );
            })}
          </svg>
        </div>
      )}
      <details>
        <summary>Mermaid source</summary>
        <pre aria-label="Mermaid sequence projection">{mermaidText}</pre>
      </details>
    </div>
  );
}
