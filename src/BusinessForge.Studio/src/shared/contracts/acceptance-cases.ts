export type CaseDraft={
  caseId:string;featureId:string;workflowId?:string;profile:'fixture-only';
  ruleIds:string[];fixtureRefs:string[];given:unknown;input:unknown;expected:unknown;
};
export type SavedCase={
  draft:CaseDraft;
  revision:{project:{workspaceId:string;projectId:string};revisionId:string;manifestSha256:string};
  version:number;irDigest:string;
};
export type CaseRun={
  caseId:string;status:'passed'|'failed'|'unsupported';reason:string|null;
  trace:readonly {refId:string;expected:unknown;actual:unknown;passed:boolean;reason:string|null}[];
};
