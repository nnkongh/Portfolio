// Kiểu dữ liệu khớp với DTO của backend (Portfolio_Phong/Dtos) và snapshot.json.

export interface SocialLink {
  id: number;
  platform: string;
  url: string;
  icon?: string | null;
  displayOrder: number;
}

export interface Profile {
  id: number;
  fullName: string;
  initials: string;
  title?: string | null;
  bio?: string | null;
  email?: string | null;
  phone?: string | null;
  avatarUrl?: string | null;
  coverUrl?: string | null;
  skills?: string[];
  socialLinks?: SocialLink[];
  updatedAt?: string | null;
}

export interface VideoImage {
  id: number;
  url: string;
  caption?: string | null;
  displayOrder: number;
}

export interface Video {
  id: number;
  title: string;
  description?: string | null;
  category?: string | null;
  tags?: string[];
  genre?: string | null;
  productionPeriod?: string | null;
  credits?: string | null;
  previewStartSeconds?: number | null;
  projectType?: string | null;
  client?: string | null;
  images?: VideoImage[];
  isFeatured: boolean;
  viewCount: number;
  durationSeconds?: number | null;
  durationText?: string;
  sizeBytes: number;
  sizeText?: string;
  thumbnailUrl?: string | null;
  /** Bản nhẹ của đoạn chiếu thử (đã cắt sẵn từ previewStartSeconds → phát từ giây 0, không tiếng). */
  previewUrl?: string | null;
  youTubeUrl?: string | null;
  videoUrl?: string | null;
  createdAt?: string;
}

export interface UpcomingProject {
  id: number;
  title: string;
  projectType?: string | null;
  role?: string | null;
  expected?: string | null;
  description?: string | null;
  credits?: string | null;
  coverUrl?: string | null;
  pdfUrl?: string | null;
  pdfFileName?: string | null;
  pdfSizeText?: string | null;
  displayOrder: number;
}

export interface SiteSnapshot {
  version: number;
  generatedAt: string;
  lastUpdatedAt?: string | null;
  profile?: Profile | null;
  categories?: string[];
  videos?: Video[];
  upcoming?: UpcomingProject[];
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
}
