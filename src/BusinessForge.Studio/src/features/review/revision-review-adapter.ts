import {approveProjectRevision} from '../../shared/api/session-api';
import type {RevisionReview} from '../../shared/contracts/studio-authoring';
import {compareDeclaredPermissions} from './permission-diff';

type PermissionInput={readonly project:string;readonly grants?:readonly unknown[]};

export const revisionReviewAdapter:RevisionReview<PermissionInput>={
  comparePermissions:compareDeclaredPermissions,
  approveRevision(session,input,signal){
    return approveProjectRevision(session.token,input,signal);
  },
};
