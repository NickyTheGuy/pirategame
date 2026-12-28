// Paper belongs to the player's own window, including AppKit's fullscreen snapshots.
#import <AppKit/AppKit.h>
#import <QuartzCore/QuartzCore.h>
#import <objc/runtime.h>
#include <vector>

static const CGFloat Rim = 8, Corner = 4;
static const NSWindowButton Kinds[] = {NSWindowCloseButton, NSWindowMiniaturizeButton, NSWindowZoomButton};

// Vary the nib and the centreline separately so each circle is drawn by hand.
static NSBezierPath *Stroke(NSPoint centre, CGFloat radius, NSInteger i, CGFloat pressure) {
    NSBezierPath *path = [NSBezierPath bezierPath];
    for (int j = 0; j < 72; ++j) {
        CGFloat a = 2*M_PI*j/72, phase = 2.1*i;
        CGFloat width = .49 + .17*sin(a+phase) + .08*cos(3*a-1);
        CGFloat r = radius + .16*sin(2*a+phase) + .10*cos(3*a-phase) + .056*sin(7*a+phase) + pressure*width;
        NSPoint p = NSMakePoint(centre.x + cos(a)*r, centre.y + sin(a)*r);
        if (j) [path lineToPoint:p]; else [path moveToPoint:p];
    }
    [path closePath];
    return path;
}

static NSBezierPath *Contour(NSRect rect, CGFloat inset) {
    return [NSBezierPath bezierPathWithRoundedRect:NSInsetRect(rect,inset,inset)
        xRadius:Corner-inset yRadius:Corner-inset];
}

@interface PGPaper : NSView {
    NSPoint dragAnchor;
    NSRect circles[3];
    NSRect positions[3];
    CGFloat titleHeight, wash, target;
    NSTimer *timer;
    CFTimeInterval previous;
}
@property(nonatomic, strong) NSImage *paper;
- (void)measure:(NSWindow *)w;
- (void)fit;
@end

@implementation PGPaper

- (void)measure:(NSWindow *)w {
    // Save the actual system metrics before removing the rounded title bar.
    titleHeight = NSHeight(w.frame)-NSMaxY(w.contentLayoutRect);
    for (int i=0; i<3; ++i) {
        NSButton *button = [w standardWindowButton:Kinds[i]];
        positions[i] = NSOffsetRect([button convertRect:button.bounds toView:nil],0,-NSHeight(w.frame));
        NSButton *control = [[NSButton alloc] initWithFrame:NSZeroRect];
        control.transparent = YES;
        control.accessibilityLabel = button.accessibilityLabel;
        control.target = w;
        control.action = i==0 ? @selector(performClose:) : i==1 ? @selector(performMiniaturize:) : @selector(toggleFullScreen:);
        [self addSubview:control];
    }
}

- (NSView *)hitTest:(NSPoint)point {
    if (self.hidden || point.y < NSMaxY(self.frame)-titleHeight) return nil;
    return [super hitTest:point];
}

- (BOOL)acceptsFirstMouse:(NSEvent *)event { return YES; }
- (BOOL)mouseDownCanMoveWindow { return NO; }
- (void)mouseDown:(NSEvent *)event {
    if (event.clickCount==2) [self.window zoom:self];
    dragAnchor = event.locationInWindow;
}

- (void)mouseDragged:(NSEvent *)event {
    NSWindow *w = self.window;
    NSRect box = w.frame;
    box.origin.x += event.locationInWindow.x-dragAnchor.x;
    box.origin.y += event.locationInWindow.y-dragAnchor.y;
    [w setFrameOrigin:[w constrainFrameRect:box toScreen:nil].origin];
}

- (void)fade:(CGFloat)value {
    target = value;
    if (timer) return;
    previous = CACurrentMediaTime();
    timer = [NSTimer timerWithTimeInterval:1./60 target:self selector:@selector(spread:) userInfo:nil repeats:YES];
    [NSRunLoop.mainRunLoop addTimer:timer forMode:NSRunLoopCommonModes];
}

- (void)spread:(NSTimer *)tick {
    CFTimeInterval now = CACurrentMediaTime();
    CGFloat delta = (now-previous)/(target ? .19 : .27);
    previous = now;
    wash = target ? MIN(1,wash+delta) : MAX(0,wash-delta);
    for (int i=0; i<3; ++i) [self setNeedsDisplayInRect:NSInsetRect(circles[i],-2,-2)];
    if (wash == target) { [timer invalidate]; timer = nil; }
}

- (void)mouseEntered:(NSEvent *)event { [self fade:1]; }
- (void)mouseExited:(NSEvent *)event { [self fade:0]; }

- (void)drawEdges:(NSRect)b {
    // Only the window layer clips the outer silhouette. Paint all the way
    // under it so antialiasing never exposes the view or a pale seam below.
    NSBezierPath *outline = [NSBezierPath bezierPathWithRect:b];
    [outline appendBezierPath:Contour(b,1)];
    outline.windingRule = NSWindingRuleEvenOdd;
    [[NSColor colorWithWhite:0 alpha:.5] setFill];
    [outline fill];

    // Follow the same arc one backing pixel inside the border, fading as
    // the surface turns away from the light at the sides.
    CGFloat pixel = 1.0/self.window.backingScaleFactor;
    NSBezierPath *lip = Contour(b,1);
    [lip appendBezierPath:Contour(b,1+pixel)];
    lip.windingRule = NSWindingRuleEvenOdd;
    NSGradient *light = [[NSGradient alloc] initWithStartingColor:[NSColor colorWithWhite:1 alpha:0]
        endingColor:[NSColor colorWithWhite:1 alpha:.68]];
    [NSGraphicsContext saveGraphicsState];
    [lip addClip];
    [light drawFromPoint:NSMakePoint(0,NSMaxY(b)-Corner) toPoint:NSMakePoint(0,NSMaxY(b)-1-pixel)
        options:NSGradientDrawsAfterEndingLocation];
    [NSGraphicsContext restoreGraphicsState];
}

- (void)drawCircle:(int)i {
    NSRect rect = circles[i];
    NSPoint c = NSMakePoint(NSMidX(rect), NSMidY(rect));
    CGFloat r = NSWidth(rect)/2 - .84;
    CGFloat wet = wash*wash*(3-2*wash);
    if (wet > 0) {
        NSColor *paint = @[[NSColor colorWithSRGBRed:.82 green:.085 blue:.042 alpha:1],
                           [NSColor colorWithSRGBRed:.98 green:.60 blue:.018 alpha:1],
                           [NSColor colorWithSRGBRed:.085 green:.49 blue:.24 alpha:1]][i];
        // Wash out from the centre. Pool the pigment along the uneven edge.
        CGFloat reach = r*(.5+.5*wet);
        for (int j=0; j<5; j++) {
            NSPoint p = NSMakePoint(c.x+.48*sin(j*3+i),c.y+.52*cos(j*4-i));
            [[paint colorWithAlphaComponent:.20*wet] setFill];
            [Stroke(p,reach-.13*j,i+j,0) fill];
        }
        [NSGraphicsContext saveGraphicsState];
        [Stroke(c,reach,i,0) addClip];
        [[paint colorWithAlphaComponent:.26*wet] setStroke];
        NSBezierPath *pool = Stroke(c,reach-.62,i,0);
        pool.lineWidth = 1.1;
        [pool stroke];
        [[paint colorWithAlphaComponent:.17*wet] setFill];
        for (int j=0; j<34; ++j) {
            CGFloat x = c.x + sin(12.47*j+i)*r, y = c.y + cos(4.62*j-i)*r;
            CGFloat d = .83 + .42*sin(j+i);
            [[NSBezierPath bezierPathWithOvalInRect:NSMakeRect(x,y,d,d)] fill];
        }
        [NSGraphicsContext restoreGraphicsState];
    }
    NSBezierPath *ring = Stroke(c,r,i,1);
    [ring appendBezierPath:Stroke(c,r,i,-1)];
    ring.windingRule = NSWindingRuleEvenOdd;
    [[NSColor colorWithSRGBRed:.18 green:.095 blue:.046 alpha:.94] setFill];
    [ring fill];
}

- (void)drawRect:(NSRect)dirty {
    NSRectFillUsingOperation(dirty,NSCompositingOperationClear);
    NSRect b = self.bounds;
    NSRect inside = NSMakeRect(Rim,Rim,NSWidth(b)-2*Rim,NSHeight(b)-titleHeight-Rim);
    NSBezierPath *paper = [NSBezierPath bezierPathWithRect:b];
    [paper appendBezierPath:Contour(inside,0)];
    paper.windingRule = NSWindingRuleEvenOdd;
    [paper addClip];
    [_paper drawInRect:b];
    [self drawEdges:b];
    // Offset both the path and its radius. The nib stays tangent all the
    // way around the opening and sits entirely within the paper.
    CGFloat width = 1.0/self.window.backingScaleFactor;
    NSBezierPath *line = Contour(inside,-width/2);
    line.lineWidth = width;
    [[NSColor colorWithSRGBRed:.23 green:.11 blue:.05 alpha:.72] setStroke];
    [line stroke];
    for (int i=0; i<3; ++i) if (NSIntersectsRect(dirty,circles[i])) [self drawCircle:i];
}

- (void)fit {
    NSWindow *w = self.window;
    self.hidden = (w.styleMask & NSWindowStyleMaskFullScreen) != 0;
    CALayer *root = self.superview.layer;
    root.cornerRadius = self.hidden ? 0 : Corner;
    root.cornerCurve = kCACornerCurveCircular;
    root.masksToBounds = YES;
    if (self.hidden) {
        [timer invalidate];
        timer = nil;
        wash = target = 0;
        return;
    }
    self.frame = self.superview.bounds;
    NSRect game = self.bounds;
    game.size.height = MAX(1, NSHeight(game)-titleHeight);
    if (!NSEqualRects(w.contentView.frame, game)) w.contentView.frame = game;
    bool changed = false;
    for (int i=0; i<3; ++i) {
        NSRect rect = NSOffsetRect(positions[i],0,NSHeight(self.bounds));
        if (NSEqualRects(rect,circles[i])) continue;
        circles[i] = rect;
        self.subviews[i].frame = rect;
        self.needsDisplay = YES;
        changed = true;
    }
    if (changed) [self updateTrackingAreas];
}

- (void)updateTrackingAreas {
    [super updateTrackingAreas];
    for (NSTrackingArea *area in self.trackingAreas)
        if (area.owner == self) [self removeTrackingArea:area];
    for (NSRect rect : circles) {
        if (NSIsEmptyRect(rect)) continue;
        [self addTrackingArea:[[NSTrackingArea alloc] initWithRect:rect
            options:NSTrackingActiveAlways|NSTrackingMouseEnteredAndExited owner:self userInfo:nil]];
    }
}
@end

static PGPaper *frame;

static BOOL CanFocus(NSWindow *, SEL) { return YES; }

static void FitPlayer(NSNotification *notification) {
    NSWindow *w = notification.object;
    static bool fitting = false;
    if (fitting || ![w.contentView.layer isKindOfClass:CAMetalLayer.class] ||
        !w.contentView.superview || w.class == NSWindow.class) return;
    fitting = true;
    if ((w.styleMask & NSWindowStyleMaskTitled) && !(w.styleMask & NSWindowStyleMaskFullScreen)) {
        if (!frame) {
            frame = [[PGPaper alloc] initWithFrame:w.contentView.superview.bounds];
            [frame measure:w];
            frame.paper = [[NSImage alloc] initWithContentsOfFile:[NSBundle.mainBundle pathForResource:@"WindowPaper" ofType:@"png"]];
            frame.wantsLayer = YES;
            frame.layer.zPosition = 1;
            frame.autoresizingMask = NSViewWidthSizable|NSViewHeightSizable;
            frame.layerContentsRedrawPolicy = NSViewLayerContentsRedrawDuringViewResize;
        }
        // The system clips titled windows outside the layer tree. Keep the
        // Unity window focusable when we remove that mask, without changing
        // NSWindow itself or replacing any method implemented by the player.
        for (SEL key : { @selector(canBecomeKeyWindow), @selector(canBecomeMainWindow) })
            class_addMethod(w.class,key,(IMP)CanFocus,method_getTypeEncoding(class_getInstanceMethod(NSWindow.class,key)));
        // The requested outer size already includes our title bar.
        NSRect box = [w contentRectForFrameRect:w.frame];
        w.styleMask &= ~NSWindowStyleMaskTitled;
        w.movable = YES;
        w.opaque = NO;
        w.backgroundColor = NSColor.clearColor;
        [w setFrame:box display:NO];
    }
    NSView *host = w.contentView.superview;
    if (!frame) {
        fitting = false;
        return;
    }
    if (frame.superview != host) [host addSubview:frame positioned:NSWindowAbove relativeTo:nil];
    [frame fit];
    if (!w.visible && !frame.hidden) [frame displayIfNeeded];
    fitting = false;
}

// Fullscreen renders one pixel per display point. Windowed rendering stays
// Retina sharp, with the standard title bar included in the requested height.
extern "C" void PGDisplaySize(int fullscreen, int *width, int *height) {
    NSScreen *screen = NSScreen.mainScreen;
    for (NSWindow *w in NSApp.windows)
        if ([w.contentView.layer isKindOfClass:CAMetalLayer.class] && w.screen) {
            screen = w.screen;
            break;
        }
    static NSSize lastWindow = {};
    NSWindow *window = frame.window;
    if (fullscreen && window && !frame.hidden)
        lastWindow = window.frame.size;
    NSRect box = screen.frame;
    CGFloat scale = 1;
    if (!fullscreen) {
        box.size.width = round(NSWidth(box)*.70);
        box.size.height = round(NSHeight(box)*.70);
        if (lastWindow.width > 0 && lastWindow.width <= NSWidth(screen.frame) &&
            lastWindow.height <= NSHeight(screen.frame)) box.size = lastWindow;
        scale = screen.backingScaleFactor;
    }
    *width = (int)round(NSWidth(box)*scale);
    *height = (int)round(NSHeight(box)*scale);
}

// The pinned Mac player's entry point forwards directly to UnityPlayer.dylib.
// Install observers before the first window is ordered onscreen. Waiting for
// scene initialization would expose the stock title bar while loading.
int PlayerMain(int argc, const char **argv);
int main(int argc, const char **argv) {
    char x[16],y[16];
    std::vector<const char *> parameters(argv,argv+argc);
    @autoreleasepool {
        NSArray *args = NSProcessInfo.processInfo.arguments;
        if (![args containsObject:@"-batchmode"] && ![args containsObject:@"-nographics"]) {
            // Size the first native window before Unity loads the first scene.
            if (![args containsObject:@"-screen-width"] && ![args containsObject:@"-screen-height"]) {
                BOOL full = [NSUserDefaults.standardUserDefaults integerForKey:@"Screenmanager Fullscreen mode"] != 3;
                NSUInteger i = [args indexOfObject:@"-screen-fullscreen"];
                if (i != NSNotFound && i+1 < args.count) full = [args[i+1] boolValue];
                int width,height;
                PGDisplaySize(full, &width, &height);
                if (width>0 && height>0) {
                    snprintf(x,sizeof(x),"%d",width);
                    snprintf(y,sizeof(y),"%d",height);
                    parameters.insert(parameters.end(),{"-screen-width",x,"-screen-height",y});
                }
            }
            for (NSString *name in @[NSWindowDidMoveNotification, NSWindowDidResizeNotification,
                    NSWindowWillStartLiveResizeNotification, NSWindowDidBecomeKeyNotification,
                    NSWindowDidChangeBackingPropertiesNotification, NSWindowDidChangeOcclusionStateNotification,
                    NSWindowDidEnterFullScreenNotification, NSWindowDidExitFullScreenNotification]) {
                [NSNotificationCenter.defaultCenter addObserverForName:name object:nil queue:nil
                    usingBlock:^(NSNotification *note) { FitPlayer(note); }];
            }
        }
    }
    parameters.push_back(nullptr);
    return PlayerMain((int)parameters.size()-1,parameters.data());
}
