import { create } from 'zustand'
import { persist } from 'zustand/middleware'

interface AuthState {
  token: string | null
  email: string | null
  userId: string | null
  setAuth: (token: string, email: string, userId: string) => void
  clearAuth: () => void
}

export const useAuthStore = create<AuthState>()(
  persist(
    (set) => ({
      token: null,
      email: null,
      userId: null,
      setAuth: (token, email, userId) => set({ token, email, userId }),
      clearAuth: () => set({ token: null, email: null, userId: null }),
    }),
    { name: 'quytrinhai-auth' },
  ),
)
