import { Button } from '../Button';
import type { StudioSection } from './StudioNavigation';

export interface WorkflowStageBarProps {
  section: StudioSection;
  isVi: boolean;
  onNavigate: (section: StudioSection) => void;
}

const STAGES: readonly { id: StudioSection; vi: string; en: string; matches: readonly StudioSection[] }[] = [
  { id: 'workbench', vi: '1. Định nghĩa & ERD', en: '1. Definition & ERD', matches: ['workbench', 'entities'] },
  { id: 'graph', vi: '2. Sơ đồ & Flow', en: '2. Diagrams & Flow', matches: ['graph', 'execution-flow'] },
  { id: 'generation', vi: '3. Sinh mã nguồn', en: '3. Code Generation', matches: ['generation'] },
  { id: 'releases', vi: '4. Phát hành', en: '4. Releases', matches: ['releases'] },
];

/**
 * Horizontal Application Factory stage bar rendered when a project is active.
 */
export function WorkflowStageBar({ section, isVi, onNavigate }: WorkflowStageBarProps) {
  return (
    <div className="bf-workflow-stage-bar" role="region" aria-label={isVi ? 'Tiến trình Application Factory' : 'Application Factory stages'}>
      {STAGES.map((stage) => {
        const active = stage.matches.includes(section);
        return (
          <Button
            key={stage.id}
            size="sm"
            variant={active ? 'primary' : 'quiet'}
            label={isVi ? stage.vi : stage.en}
            onActivate={() => onNavigate(stage.id)}
          />
        );
      })}
    </div>
  );
}
