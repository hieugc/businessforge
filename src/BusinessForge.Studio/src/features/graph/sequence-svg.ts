export interface SequenceMessage {
  from: string;
  to: string;
  label: string;
  dashed: boolean;
}

export interface ParsedSequenceDiagram {
  participants: string[];
  messages: SequenceMessage[];
}

/**
 * Parses Mermaid sequenceDiagram text into participants and ordered message arrows.
 */
export function parseMermaidSequence(mermaidText: string): ParsedSequenceDiagram {
  const participants: string[] = [];
  const seen = new Set<string>();
  const addParticipant = (name: string) => {
    const clean = name.trim();
    if (clean && !seen.has(clean)) {
      seen.add(clean);
      participants.push(clean);
    }
  };

  const messages: SequenceMessage[] = [];
  for (const rawLine of mermaidText.split(/\r?\n/)) {
    const line = rawLine.trim();
    if (!line || line.startsWith('sequenceDiagram')) continue;
    const partMatch = /^participant\s+([^\s]+)(?:\s+as\s+(.+))?$/i.exec(line);
    if (partMatch) {
      addParticipant(partMatch[1]);
      continue;
    }
    const msgMatch = /^([^\s-]+)\s*(-->>|->>|-->|->)\s*([^:\s]+)\s*:\s*(.*)$/.exec(line);
    if (msgMatch) {
      const from = msgMatch[1].trim();
      const to = msgMatch[3].trim();
      addParticipant(from);
      addParticipant(to);
      messages.push({
        from,
        to,
        label: msgMatch[4].trim(),
        dashed: msgMatch[2].startsWith('--'),
      });
    }
  }

  return { participants, messages };
}
