import type { Project, Session } from '../../src/shared/api/session-api.ts';
import type { GuideSection } from '../../src/features/guide/guide-schema.ts';

export function buildSession(overrides: Partial<Session> = {}): Session {
  return {
    token: 'test-token',
    userId: 'user-1',
    workspaceId: 'ws-1',
    role: 'Editor',
    ...overrides,
  };
}

export function buildProject(overrides: Partial<Project> = {}): Project {
  return {
    id: 'crm',
    name: 'CRM',
    description: 'CRM sample project',
    entityCount: 2,
    ...overrides,
  };
}

export function buildGuideSection(overrides: Partial<GuideSection> = {}): GuideSection {
  return {
    id: 'sec-1',
    order: 1,
    title: 'Giới thiệu',
    category: 'Cơ bản',
    summary: 'Tổng quan về BusinessForge',
    scenePreset: 'architecture-layers',
    nodes: [],
    steps: [{ id: 'st-1', title: 'Bước 1', detail: 'Mở Studio' }],
    ...overrides,
  };
}
