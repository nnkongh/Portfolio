// Tên hiển thị của liên kết mạng xã hội, dùng chung cho trang chủ và trang quản trị.
window.platformName = (() => {
  const NAMES = {
    behance: 'Behance', dribbble: 'Dribbble', facebook: 'Facebook', github: 'GitHub',
    instagram: 'Instagram', linkedin: 'LinkedIn', threads: 'Threads', tiktok: 'TikTok',
    vimeo: 'Vimeo', x: 'X', youtube: 'YouTube', zalo: 'Zalo',
  };
  const capitalize = text => text.charAt(0).toUpperCase() + text.slice(1);

  return link => {
    if (NAMES[link.platform]) return NAMES[link.platform];
    if (link.platform !== 'website') return capitalize(link.platform);
    // Trang chưa có trong danh sách: lấy tên từ địa chỉ, ví dụ pinterest.com → Pinterest
    return capitalize(new URL(link.url).hostname.replace(/^www\./, '').split('.')[0]);
  };
})();
