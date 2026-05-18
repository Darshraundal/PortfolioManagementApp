export interface User {
  fullName: string;
  email: string;
  subscriptionPlan: 'FREE' | 'PRO';
}

export interface AuthResponse {
  token: string;
  fullName: string;
  email: string;
  subscriptionPlan: 'FREE' | 'PRO';
}

export interface LoginRequest {
  email: string;
  password: string;
}

export interface RegisterRequest {
  fullName: string;
  email: string;
  password: string;
}
