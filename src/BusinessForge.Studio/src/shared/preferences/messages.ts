import {ApiError} from '../api/api-error.ts';
import type {Locale} from './preferences.ts';

const vi = {
  language: 'Ngôn ngữ', theme: 'Giao diện', light: 'Sáng', dark: 'Tối', system: 'Theo hệ thống',
  signIn: 'Đăng nhập', signOut: 'Đăng xuất', username: 'Tên đăng nhập', password: 'Mật khẩu',
  signingIn: 'Đang đăng nhập…', signInIntro: 'Truy cập các dự án trong workspace được cấp quyền.',
  studio: 'Không gian thiết kế ứng dụng', footer: 'BusinessForge · Không gian làm việc',
  overview: 'TỔNG QUAN WORKSPACE', projects: 'Dự án', workspace: 'Workspace', reload: 'Làm mới',
  guide: 'Hướng dẫn (3D)', supportRef: 'Mã hỗ trợ',
  invalidCredentials: 'Tên đăng nhập hoặc mật khẩu không đúng.',
  invalidInput: 'Thông tin đăng nhập chưa hợp lệ. Vui lòng kiểm tra lại.',
  expiredSession: 'Phiên đăng nhập không còn hợp lệ. Vui lòng đăng nhập lại.',
  accessDenied: 'Tài khoản chưa có quyền vào workspace này.',
  routeUnavailable: 'Studio không kết nối đúng dịch vụ đăng nhập. Vui lòng báo quản trị viên.',
  retryLater: 'Bạn đã thử quá nhiều lần. Vui lòng chờ rồi thử lại.',
  serviceUnavailable: 'Dịch vụ đăng nhập đang tạm ngừng. Vui lòng thử lại.',
  internalError: 'Dịch vụ gặp lỗi khi xử lý đăng nhập. Vui lòng thử lại.',
  genericError: 'Không thể đăng nhập lúc này. Vui lòng thử lại.',
} as const;

export type MessageKey = keyof typeof vi;
const en: Record<MessageKey, string> = {
  language: 'Language', theme: 'Theme', light: 'Light', dark: 'Dark', system: 'System',
  signIn: 'Sign in', signOut: 'Sign out', username: 'Username', password: 'Password',
  signingIn: 'Signing in…', signInIntro: 'Access the projects in your assigned workspace.',
  studio: 'Application design workspace', footer: 'BusinessForge · Workspace',
  overview: 'WORKSPACE OVERVIEW', projects: 'Projects', workspace: 'Workspace', reload: 'Refresh',
  guide: 'Guide (3D)', supportRef: 'Support reference',
  invalidCredentials: 'The username or password is incorrect.',
  invalidInput: 'Check the information you entered and try again.',
  expiredSession: 'Your sign-in session is no longer valid. Please sign in again.',
  accessDenied: 'Your account does not have access to this workspace.',
  routeUnavailable: 'Studio cannot reach the correct sign-in service. Please contact your administrator.',
  retryLater: 'Too many attempts. Please wait before trying again.',
  serviceUnavailable: 'The sign-in service is unavailable. Please try again.',
  internalError: 'The service failed to process your sign-in. Please try again.',
  genericError: 'Could not sign in right now. Please try again.',
};

export function translate(locale: Locale, key: MessageKey): string {
  return locale === 'en' ? en[key] : vi[key];
}

const authMessages: Readonly<Record<string, MessageKey>> = {
  INVALID_CREDENTIALS: 'invalidCredentials', VALIDATION_FAILED: 'invalidInput',
  UNAUTHENTICATED: 'expiredSession', FORBIDDEN: 'accessDenied', RATE_LIMITED: 'retryLater',
  ROUTE_NOT_FOUND: 'routeUnavailable', METHOD_NOT_ALLOWED: 'routeUnavailable',
  INVALID_API_RESPONSE: 'routeUnavailable', SERVICE_UNAVAILABLE: 'serviceUnavailable',
  NETWORK_ERROR: 'serviceUnavailable', INTERNAL_ERROR: 'internalError',
};
export function authErrorMessageKey(error: unknown): MessageKey {
  if (!(error instanceof ApiError) || !error.code) return 'genericError';
  return Object.hasOwn(authMessages, error.code) ? authMessages[error.code] : 'genericError';
}
