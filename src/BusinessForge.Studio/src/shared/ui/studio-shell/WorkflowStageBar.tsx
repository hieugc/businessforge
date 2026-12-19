import { Button } from '../Button';
import { Icon } from '../Icon';
import type { StudioSection } from './StudioNavigation';

export interface WorkflowStageBarProps {
  section: StudioSection;
  isVi: boolean;
  onNavigate: (section: StudioSection) => void;
}

type WorkflowStageId =
  | 'requirements'
  | 'business-design'
  | 'architecture'
  | 'ui-ux'
  | 'specifications'
  | 'implementation'
  | 'build-test'
  | 'acceptance';

const STAGES: readonly {
  id: WorkflowStageId;
  target: StudioSection;
  vi: string;
  en: string;
  matches: readonly StudioSection[];
}[] = [
  { id: 'requirements', target: 'projects', vi: '1. Yêu cầu', en: '1. Requirements', matches: ['projects'] },
  { id: 'business-design', target: 'workbench', vi: '2. Thiết kế nghiệp vụ', en: '2. Business Design', matches: ['workbench', 'entities', 'graph', 'execution-flow'] },
  { id: 'architecture', target: 'architecture-profiles', vi: '3. Kiến trúc', en: '3. Architecture', matches: ['architecture-profiles'] },
  { id: 'ui-ux', target: 'app-designer', vi: '4. UI/UX', en: '4. UI/UX', matches: ['app-designer'] },
  { id: 'specifications', target: 'spec-factory', vi: '5. Đặc tả', en: '5. Specifications', matches: ['spec-factory'] },
  { id: 'implementation', target: 'impl-factory', vi: '6. Triển khai', en: '6. Implementation', matches: ['impl-factory', 'agent-workbench'] },
  { id: 'build-test', target: 'generation', vi: '7. Build & Kiểm thử', en: '7. Build & Test', matches: ['generation'] },
  { id: 'acceptance', target: 'releases', vi: '8. Nghiệm thu', en: '8. Acceptance', matches: ['releases'] },
];

/**
 * Horizontal Application Factory stage bar aligned with Support WORKFLOW_STAGES.
 */
export function WorkflowStageBar({ section, isVi, onNavigate }: WorkflowStageBarProps) {
  return (
    <nav className="bf-workflow-stage-bar" aria-label={isVi ? 'Tiến trình Application Factory' : 'Application Factory stages'}>
      {STAGES.map((stage, idx) => {
        const active = stage.matches.includes(section);
        return (
          <span key={stage.id} className="bf-workflow-stage-bar__item">
            <Button
              size="sm"
              variant={active ? 'primary' : 'quiet'}
              aria-current={active ? 'step' : undefined}
              label={isVi ? stage.vi : stage.en}
              onActivate={() => onNavigate(stage.target)}
            />
            {idx < STAGES.length - 1 && (
              <Icon name="chevron-right" size={12} className="bf-workflow-stage-bar__sep" />
            )}
          </span>
        );
      })}
    </nav>
  );
}
